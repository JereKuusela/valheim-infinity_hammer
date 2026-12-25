
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection.Emit;
using HarmonyLib;
using ServerDevcommands;
using UnityEngine;
namespace InfinityHammer;


[HarmonyPatch]
public static class Manipulation
{
  [HarmonyPatch(typeof(Player), nameof(Player.FindClosestSnapPoints)), HarmonyPrefix]
  static bool DisableSnapsWhenFrozen() => !Position.Override.HasValue;

  static Vector3 CurrentNormal = Vector3.up;
  [HarmonyPatch(typeof(Player), nameof(Player.PieceRayTest)), HarmonyPostfix]
  static void FreezePlacementMarker(ref Vector3 point, ref Vector3 normal, ref Piece piece, ref Heightmap heightmap, ref Collider waterSurface, ref bool __result)
  {
    if (__result && Grid.Enabled)
    {
      point = Grid.Apply(point, heightmap ? Vector3.up : normal);
      if (heightmap)
      {
        // +2 meters so that floors and small objects will be hit by the collision check.
        point.y = ZoneSystem.instance.GetGroundHeight(point) + 2f;
        if (Physics.Raycast(point, Vector3.down, out var raycastHit, 50f, Player.m_localPlayer.m_placeRayMask))
        {
          point = raycastHit.point;
          normal = raycastHit.normal;
        }
      }
    }
    if (Position.Override.HasValue)
    {
      point = Position.Override.Value;
      normal = CurrentNormal;
      __result = true;
#nullable disable
      piece = null;
      heightmap = null;
      waterSurface = null;
#nullable enable
    }
    else if (__result)
    {
      CurrentNormal = normal;
    }
  }

  ///<summary>Then override snapping and other modifications for the final result (and some rules are checked too).</summary>
  [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacementGhost)), HarmonyTranspiler]
  static IEnumerable<CodeInstruction> OverridePlacementGhost(IEnumerable<CodeInstruction> instructions)
  {
    return new CodeMatcher(instructions)
          .MatchForward(
              useEnd: false,
              new CodeMatch(
                  OpCodes.Call,
                  AccessTools.Method(typeof(Location), nameof(Location.IsInsideNoBuildLocation))))
          .Advance(-2)
          // If-branches require using ops from the IsInsideBuildLocation so just duplicate the used ops afterwards.
          .Insert(new CodeInstruction(OpCodes.Call, Transpilers.EmitDelegate<Action<GameObject>>(Position.Apply).operand),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(Player), nameof(Player.m_placementGhost)))
          )
          .InstructionEnumeration();
  }

  [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacementGhost)), HarmonyTranspiler]
  static IEnumerable<CodeInstruction> TiltPlacementGhost(IEnumerable<CodeInstruction> instructions)
  {
    var matcher = new CodeMatcher(instructions)
          .MatchForward(false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(Player), nameof(Player.m_placeRotation))))
          .MatchForward(false, new CodeMatch(OpCodes.Stloc_S));
    var rotation = matcher.Operand;
    return matcher
          .Advance(1)
          .Insert(new CodeInstruction(OpCodes.Ldloc_S, rotation),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(PlaceRotation), nameof(PlaceRotation.ApplyTilt))),
                new CodeInstruction(OpCodes.Stloc_S, rotation)
          )
          .InstructionEnumeration();
  }

  [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipItem)), HarmonyPrefix]
  static void UnfreezeOnUnequip(Humanoid __instance, ItemDrop.ItemData item)
  {
    if (__instance != Player.m_localPlayer || item == null) return;
    if (Configuration.UnfreezeOnUnequip) Position.Unfreeze();
  }

  [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacementGhost)), HarmonyPrefix]
  static void DisableSnapCycleWhenTypingPrefix(Player __instance, ref int __state)
  {
    __state = __instance.m_manualSnapPoint;
  }
  [HarmonyPatch(typeof(Player), nameof(Player.UpdatePlacementGhost)), HarmonyPostfix]
  static void DisableSnapCycleWhenTypingPostfix(Player __instance, int __state)
  {
    if (!__instance.TakeInput()) __instance.m_manualSnapPoint = __state;
  }
}

public static class Grid
{
  public static bool Enabled => Precision != 0f || Selection.Get().TerrainGrid;
  private static float Precision;
  private static Vector3 Center;
  private static Vector3 PreciseCenter;
  public static Vector3 Apply(Vector3 point, Vector3 normal)
  {
    var precision = Precision;
    var center = Center;
    if (precision == 0f && Selection.Get().TerrainGrid)
    {
      precision = 1f;
      center = PreciseCenter;
    }
    if (precision == 0f) return point;
    var rotation = Quaternion.FromToRotation(Vector3.up, normal);
    point = rotation * point;
    var c = rotation * center;
    point.x = c.x + Mathf.Round((point.x - c.x) / precision) * precision;
    point.z = c.z + Mathf.Round((point.z - c.z) / precision) * precision;
    return Quaternion.Inverse(rotation) * point;
  }
  public static void Toggle(float precision, Vector3 center)
  {
    if (Precision == precision) Precision = 0f;
    else
    {
      Center = center;
      Precision = precision;
    }
  }
  public static void SetPreciseMode(Vector3 center)
  {
    PreciseCenter = center;
  }
}
public enum MoveMode
{
  Hybrid,
  World,
  Object,
  Player
}
public static class Position
{
  public static Vector3? Override = null;
  public static Vector3 Offset = Vector3.zero;
  public static MoveMode Mode = MoveMode.Hybrid;
  public static float PlayerYaw = 0f;
  public static Quaternion Frame(Quaternion rotation)
  {
    if (Mode == MoveMode.World || Selection.Get().TerrainGrid) return Quaternion.identity;
    if (Mode == MoveMode.Player) return Quaternion.Euler(0f, PlayerYaw, 0f);
    var center = Mode == MoveMode.Object ? CenterPiece : null;
    return center ? rotation * center!.localRotation : rotation;
  }
  private static GameObject? CenterGhost;
  private static Transform? Center;
  public static Transform? CenterPiece
  {
    get
    {
      if (Selection.Get() is not ObjectSelection { UsesSelectionRoot: true }) return null;
      var ghost = Helper.GetPlayer().m_placementGhost;
      if (!ghost) return null;
      if (ghost != CenterGhost)
      {
        CenterGhost = ghost;
        Center = null;
        foreach (var child in Snapping.GetChildren(ghost))
        {
          if (!Center || child.transform.localPosition.sqrMagnitude < Center!.localPosition.sqrMagnitude)
            Center = child.transform;
        }
      }
      return Center;
    }
  }
  public static void SetMode(MoveMode mode, Quaternion rotation)
  {
    var world = Frame(rotation) * Offset;
    Mode = mode;
    if (mode == MoveMode.Player) PlayerYaw = PlaceRotation.Snap(Helper.GetPlayer().GetLookYaw().eulerAngles.y, rotation.eulerAngles.y);
    Offset = Quaternion.Inverse(Frame(rotation)) * world;
  }
  public static void ToggleFreeze()
  {
    if (Override.HasValue)
      Unfreeze();
    else
      Freeze();
  }
  public static void Freeze(Vector3 position)
  {
    Override = position;
  }
  public static void Freeze()
  {
    var player = Helper.GetPlayer();
    var ghost = player.m_placementGhost;
    Override = ghost ? Deapply(ghost.transform.position, ghost.transform.rotation) : player.transform.position;
  }
  public static void Unfreeze()
  {
    Override = null;
    if (Configuration.ResetOffsetOnUnfreeze) Offset = Vector3.zero;
  }
  private static GameObject? LastGhost;
  private static Quaternion LastRotation;
  public static void Apply(GameObject ghost)
  {
    var rotation = ghost.transform.rotation;
    if (ghost != LastGhost || rotation != LastRotation)
    {
      if (ghost == LastGhost && (Mode == MoveMode.World || Mode == MoveMode.Player) && !Selection.Get().TerrainGrid)
      {
        var frame = Frame(rotation);
        Offset = Quaternion.Inverse(frame) * rotation * Quaternion.Inverse(LastRotation) * frame * Offset;
      }
      LastGhost = ghost;
      LastRotation = rotation;
    }
    if (Selection.Get().PlayerHeight)
    {
      var player = Helper.GetPlayer();
      ghost.transform.position = new Vector3(ghost.transform.position.x, player.transform.position.y, ghost.transform.position.z);
    }
    ghost.transform.position = Apply(ghost.transform.position, ghost.transform.rotation);
  }
  public static Vector3 Apply(Vector3 point, Quaternion rotation)
  {
    if (Override.HasValue)
      point = Override.Value;
    rotation = Frame(rotation);
    point += rotation * Vector3.right * Offset.x;
    point += rotation * Vector3.up * Offset.y;
    point += rotation * Vector3.forward * Offset.z;
    return point;
  }
  public static Vector3 Deapply(Vector3 point, Quaternion rotation)
  {
    if (Override.HasValue)
      point = Override.Value;
    rotation = Frame(rotation);
    point -= rotation * Vector3.right * Offset.x;
    point -= rotation * Vector3.up * Offset.y;
    point -= rotation * Vector3.forward * Offset.z;
    return point;
  }
  public static void SetX(float value)
  {
    Offset.x = value;
  }
  public static void SetY(float value)
  {
    Offset.y = value;
  }
  public static void SetZ(float value)
  {
    Offset.z = value;
  }
  public static void MoveLeft(float value)
  {
    if (Selection.Get().TerrainGrid) value = Mathf.Max(value, 1f);
    Offset.x = Helper.Round(Offset.x - value);
  }
  public static void MoveRight(float value)
  {
    if (Selection.Get().TerrainGrid) value = Mathf.Max(value, 1f);
    Offset.x = Helper.Round(Offset.x + value);
  }
  public static void MoveDown(float value)
  {
    Offset.y = Helper.Round(Offset.y - value);
  }
  public static void MoveUp(float value)
  {
    Offset.y = Helper.Round(Offset.y + value);
  }
  public static void MoveBackward(float value)
  {
    if (Selection.Get().TerrainGrid) value = Mathf.Max(value, 1f);
    Offset.z = Helper.Round(Offset.z - value);
  }
  public static void MoveForward(float value)
  {
    if (Selection.Get().TerrainGrid) value = Mathf.Max(value, 1f);
    Offset.z = Helper.Round(Offset.z + value);
  }
  public static void Set(Vector3 value)
  {
    Offset = value;
  }
  public static void Move(Vector3 value)
  {
    Offset += value;
  }

  public static void Print(Terminal terminal)
  {
    if (Configuration.DisableOffsetMessages) return;
    HammerHelper.Message(terminal, $"Offset set to forward: {Offset.z.ToString("F1", CultureInfo.InvariantCulture)}, up: {Offset.y.ToString("F1", CultureInfo.InvariantCulture)}, right: {Offset.x.ToString("F1", CultureInfo.InvariantCulture)}.");
  }
}
