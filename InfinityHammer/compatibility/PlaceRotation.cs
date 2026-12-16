using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using ServerDevcommands;
using UnityEngine;
namespace InfinityHammer;
public static class PlaceRotation
{
  public static Assembly? Comfy = null;
  public static Assembly? Reloaded = null;
  public static Quaternion Tilt = Quaternion.identity;
  public static void Set(GameObject obj)
  {
    SetYaw(obj.transform.rotation);
    if (Comfy != null) ComfySet(obj.GetComponent<Piece>());
    if (Reloaded != null) SetReloaded(obj.transform.rotation);
  }
  public static void Set(Quaternion rotation)
  {
    SetYaw(rotation);
    if (Comfy == null && Reloaded == null) return;
    var ghost = HammerHelper.GetPlacementGhost();
    if (!ghost) return;
    ghost.transform.rotation = rotation;
    if (Comfy != null) ComfySet(ghost.GetComponent<Piece>());
    if (Reloaded != null) SetReloaded(ghost.transform.rotation);
  }
  private static void SetYaw(Quaternion rotation)
  {
    var player = Helper.GetPlayer();
    player.m_placeRotation = Mathf.RoundToInt(rotation.eulerAngles.y / 22.5f);
    RotateArrow.SyncYaw(player.m_placeRotation);
    if (Comfy == null && Reloaded == null)
      Tilt = Quaternion.Inverse(Quaternion.Euler(0f, player.m_placeRotation * 22.5f, 0f)) * rotation;
  }
  public static Quaternion ApplyTilt(Quaternion rotation) => rotation * Tilt;
  public static void RotateX(float rotation)
  {
    RotateArrow.Show(0, rotation);
    Rotate(new Vector3(rotation, 0f, 0f));
  }
  public static void RotateY(float rotation)
  {
    var player = Helper.GetPlayer();
    player.m_placeRotation = Mathf.RoundToInt(((player.m_placeRotation * 22.5f) + rotation) / 22.5f);
    RotateArrow.Show(1, rotation);
    Rotate(new Vector3(0f, rotation, 0f));
  }
  public static void RotateZ(float rotation)
  {
    RotateArrow.Show(2, rotation);
    Rotate(new Vector3(0f, 0f, rotation));
  }
  private static void Rotate(Vector3 rotation) => Rotate(Quaternion.Euler(rotation));
  private static void Rotate(Quaternion rotation)
  {
    var ghost = HammerHelper.GetPlacementGhost();
    if (!ghost) return;
    Set(ghost.transform.rotation * rotation);
  }
  public static float Snap(float yaw, float origin)
  {
    var step = SnapStep();
    return Mathf.Repeat(origin + Mathf.Round(Mathf.DeltaAngle(origin, yaw) / step) * step, 360f);
  }
  private static float SnapStep()
  {
    if (Comfy == null) return Reloaded == null ? Configuration.RotateAmount : 22.5f;
    var divisions = AccessTools.Property(Comfy.GetType("ComfyGizmo.PluginConfig"), "SnapDivisions")?.GetValue(null) as ConfigEntry<int>;
    return divisions == null ? 22.5f : 180f / divisions.Value;
  }
  private static Type ComfyType() => Comfy!.GetType("ComfyGizmo.RotationManager");
  private static void ComfySet(Piece piece) => AccessTools.Method(ComfyType(), "MatchPieceRotation").Invoke(null, [piece]);
  private static GameObject GetReloaded()
  {
    var gizmo = GameObject.Find("GizmoRoot(Clone)");
    if (gizmo) return gizmo;
    var player = Player.m_localPlayer;
    if (player)
    {
      // Gizmo needs these to ensure that it is initialized properly.
      player.UpdatePlacementGhost(false);
      player.UpdatePlacement(false, 0);
    }
    return GameObject.Find("GizmoRoot(Clone)");
  }
  private static void SetReloaded(Quaternion rotation)
  {
    var gizmo = GetReloaded();
    if (gizmo) gizmo.transform.rotation = rotation;
  }
}
