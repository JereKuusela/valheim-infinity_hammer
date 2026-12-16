using System;
using System.Collections.Generic;
using System.Linq;
using ServerDevcommands;
using UnityEngine;

namespace InfinityHammer;

public class HammerZoopCommand
{
  private static void Command(string direction, string action, string reverse)
  {
    AutoComplete.Register($"hammer_zoop_{direction}", (int index) =>
    {
      if (index == 0) return ParameterInfo.Create($"Meters towards the {direction} direction (<color=yellow>number</color> or <color=yellow>number*auto</color> for automatic step size).");
      return ParameterInfo.None;
    });
    Helper.Command($"hammer_zoop_{direction}", $"[value=auto] - Zoops towards the {direction} direction.", (args) =>
    {
      HammerHelper.GetPlacementGhost();
      var value = "auto";
      if (args.Args.Length > 1)
        value = args[1];
      var zoop = Parse.Direction(args.Args, 2) < 0 ? reverse : action;
      if (Selection.Get() is not ObjectSelection selected)
        return;
      try
      {

        if (zoop == "left")
          selected.ZoopLeft(value);
        else if (zoop == "right")
          selected.ZoopRight(value);
        else if (zoop == "up")
          selected.ZoopUp(value);
        else if (zoop == "down")
          selected.ZoopDown(value);
        else if (zoop == "forward")
          selected.ZoopForward(value);
        else if (zoop == "backward")
          selected.ZoopBackward(value);
      }
      catch (InvalidOperationException e)
      {
        selected.ZoopReset();
        throw e;
      }
    });
  }
  public HammerZoopCommand()
  {
    Command("left", "left", "right");
    Command("right", "right", "left");
    Command("down", "down", "up");
    Command("up", "up", "down");
    Command("backward", "backward", "forward");
    Command("forward", "forward", "backward");
    AutoComplete.Register($"hammer_zoop_reset", (int index) => ParameterInfo.None);
    Helper.Command($"hammer_zoop_reset", $"- Resets the zoop offset.", (args) =>
    {
      HammerHelper.GetPlacementGhost();
      if (Selection.Get() is not ObjectSelection selected)
        return;
      selected.ZoopReset();
    });
  }
}
public partial class ObjectSelection : BaseSelection
{

  private int ZoopsX = 0;
  private int ZoopsY = 0;
  private int ZoopsZ = 0;
  private Vector3 ZoopOffset = new();
  private Quaternion ZoopRotation = Quaternion.identity;
  private readonly Dictionary<Vector3Int, List<GameObject>> Zoops = [];
  public static ZoopMode ZoopMode = ZoopMode.Straight;
  public void ZoopReset()
  {
    RemoveZoops();
    ZoopsX = 0;
    ZoopsY = 0;
    ZoopsZ = 0;
    ZoopOffset = new();
    ZoopPostprocess();
  }
  public void ZoopRefresh()
  {
    if (Zoops.Count == 0) return;
    var indices = Zoops.Keys.ToList();
    RemoveZoops();
    foreach (var index in indices)
      AddChildSub(index);
    ZoopPostprocess();
  }
  private void RemoveZoops()
  {
    foreach (var zoop in Zoops.Values.SelectMany(objs => objs))
    {
      if (zoop)
        RemoveObject(zoop);
    }
    Zoops.Clear();
  }
  private void RemoveChildSub(Vector3Int index)
  {
    foreach (var obj in Zoops[index])
      RemoveObject(obj);
    Zoops.Remove(index);
  }
  private void RemoveChildX()
  {
    for (var y = 0; Math.Abs(y) <= Math.Abs(ZoopsY); y += Sign(ZoopsY))
      for (var z = 0; Math.Abs(z) <= Math.Abs(ZoopsZ); z += Sign(ZoopsZ))
        RemoveChildSub(new(ZoopsX, y, z));
  }
  private void RemoveChildY()
  {
    for (var x = 0; Math.Abs(x) <= Math.Abs(ZoopsX); x += Sign(ZoopsX))
      for (var z = 0; Math.Abs(z) <= Math.Abs(ZoopsZ); z += Sign(ZoopsZ))
        RemoveChildSub(new(x, ZoopsY, z));
  }
  private void RemoveChildZ()
  {
    for (var x = 0; Math.Abs(x) <= Math.Abs(ZoopsX); x += Sign(ZoopsX))
      for (var y = 0; Math.Abs(y) <= Math.Abs(ZoopsY); y += Sign(ZoopsY))
        RemoveChildSub(new(x, y, ZoopsZ));
  }
  private void AddChildSub(Vector3Int index)
  {
    var baseObjects = BaseObjects;
    var (target, turn) = GetPose(index);
    var (origin, originTurn) = Zoops.Count > 0 ? GetPose(Zoops.First().Key) : (Vector3.zero, Quaternion.identity);
    var rotation = turn * Quaternion.Inverse(originTurn);
    var positions = baseObjects.Select(obj => target + rotation * ((UsesSelectionRoot ? obj.transform.localPosition : Vector3.zero) - origin)).ToList();
    Zoops[index] = baseObjects.Select((obj, i) => AddObject(obj.GetComponent<ZNetView>(), positions[i], Objects[i])).ToList();
    foreach (var obj in Zoops[index])
      obj.transform.localRotation = rotation * obj.transform.localRotation;
    if (Configuration.ZoopMagic == ZoopMagicMode.Mild) Center();
    if (Configuration.ZoopMagic == ZoopMagicMode.Wild) CenterOnRandomChild();
  }
  private void CenterOnRandomChild()
  {
    var children = Snapping.GetChildren(SelectedPrefab);
    var child = children[UnityEngine.Random.Range(0, children.Count)];
    var shift = child.transform.localPosition;
    foreach (Transform tr in SelectedPrefab.transform)
      tr.position -= shift;
  }
  private void Center()
  {
    var children = Snapping.GetChildren(SelectedPrefab);
    Bounds bounds = new();
    foreach (var child in children)
      bounds.Encapsulate(child.transform.position);
    var center = bounds.center;
    foreach (Transform tr in SelectedPrefab.transform)
      tr.position -= center;
  }
  private void AddChildX(string offset)
  {
    UpdateOffsetX(offset);
    for (var y = 0; Math.Abs(y) <= Math.Abs(ZoopsY); y += Sign(ZoopsY))
      for (var z = 0; Math.Abs(z) <= Math.Abs(ZoopsZ); z += Sign(ZoopsZ))
        AddChildSub(new(ZoopsX, y, z));
  }
  private void AddChildY(string offset)
  {
    UpdateOffsetY(offset);
    for (var x = 0; Math.Abs(x) <= Math.Abs(ZoopsX); x += Sign(ZoopsX))
      for (var z = 0; Math.Abs(z) <= Math.Abs(ZoopsZ); z += Sign(ZoopsZ))
        AddChildSub(new(x, ZoopsY, z));
  }

  private void AddChildZ(string offset)
  {
    UpdateOffsetZ(offset);
    for (var x = 0; Math.Abs(x) <= Math.Abs(ZoopsX); x += Sign(ZoopsX))
      for (var y = 0; Math.Abs(y) <= Math.Abs(ZoopsY); y += Sign(ZoopsY))
        AddChildSub(new(x, y, ZoopsZ));
  }
  private (Vector3, Quaternion) GetPose(Vector3Int index)
  {
    var step = ZoopOffset + Configuration.ZoopGap * Vector3.one;
    var offset = step;
    offset.x *= index.x;
    offset.y *= index.y;
    offset.z *= index.z;
    var angle = ZoopMode == ZoopMode.Curve ? Configuration.ZoopCurveAngle : 0f;
    if (angle == 0f) return (ZoopRotation * offset, Quaternion.identity);
    var turn = Quaternion.Euler(0f, angle * index.x, 0f);
    var center = Vector3.forward * (step.x / 2f / Mathf.Tan(angle * Mathf.Deg2Rad / 2f));
    offset.x = 0f;
    return (ZoopRotation * (turn * (center + offset) - center), turn);
  }
  private List<GameObject> BaseObjects
  {
    get
    {
      if (Zoops.Count > 0)
        return Zoops.First().Value;
      if (UsesSelectionRoot)
        return Snapping.GetChildren(SelectedPrefab);
      return [SelectedPrefab];
    }
  }
  private void UpdateOffsetX(string offset)
  {
    ZoopOffset.x = ParseZoopSize(offset).x;
  }
  private void UpdateOffsetY(string offset)
  {
    ZoopOffset.y = ParseZoopSize(offset).y;
  }
  private void UpdateOffsetZ(string offset)
  {
    ZoopOffset.z = ParseZoopSize(offset).z;
  }
  private Vector3 ParseZoopSize(string value)
  {
    var objs = BaseObjects;
    if (objs.Count == 1)
      return Vector3.Scale(HammerHelper.ParseSize(objs[0], value), GetZoopScale(objs[0]));
    var pieces = objs.Where(obj => !IsItem(obj)).ToList();
    if (pieces.Count == 0) pieces = objs;
    if (Zoops.Count == 0)
      ZoopRotation = GetZoopRotation(pieces);
    if (!value.Contains("auto"))
      return HammerHelper.ParseSize(objs[0], value);
    var measured = pieces.Where(obj => HammerMeasureCommand.TryGetSize(obj, out _)).ToList();
    if (measured.Count == 0) throw new InvalidOperationException("Missing object dimensions.");
    var bounds = GetZoopBounds(measured[0]);
    foreach (var obj in measured)
      bounds.Encapsulate(GetZoopBounds(obj));
    return Parse.Multiplier(value) * bounds.size;
  }
  private static bool IsItem(GameObject obj)
  {
    var prefab = ZNetScene.instance.GetPrefab(Utils.GetPrefabName(obj));
    return prefab && prefab.GetComponent<ItemDrop>();
  }
  private Vector3 GetZoopScale(GameObject obj)
  {
    var scale = UsesSelectionRoot ? obj.transform.localScale : Vector3.one;
    var prefabScale = GetPrefabScale(Utils.GetPrefabName(obj).GetStableHashCode());
    return new(scale.x / prefabScale.x, scale.y / prefabScale.y, scale.z / prefabScale.z);
  }
  private static Quaternion GetZoopRotation(List<GameObject> objs)
  {
    var yaws = objs.Select(obj => Mathf.Repeat(obj.transform.localEulerAngles.y + 45f, 90f) - 45f);
    var yaw = yaws.GroupBy(Mathf.Round).OrderByDescending(group => group.Count()).First().First();
    return Quaternion.Euler(0f, yaw, 0f);
  }
  private Bounds GetZoopBounds(GameObject obj)
  {
    HammerMeasureCommand.TryGetSize(obj, out var size);
    size = Vector3.Scale(size, GetZoopScale(obj));
    var toZoop = Quaternion.Inverse(ZoopRotation);
    var rotation = toZoop * obj.transform.localRotation;
    var x = rotation * new Vector3(size.x, 0f, 0f);
    var y = rotation * new Vector3(0f, size.y, 0f);
    var z = rotation * new Vector3(0f, 0f, size.z);
    return new(toZoop * obj.transform.localPosition, Abs(x) + Abs(y) + Abs(z));
  }
  private static Vector3 Abs(Vector3 value) => new(Math.Abs(value.x), Math.Abs(value.y), Math.Abs(value.z));
  private void ZoopPostprocess()
  {
    if (UsesSelectionRoot && !HasCustomSnapPoints && Configuration.Snapping != SnappingMode.Off)
      Snapping.RegenerateSnapPoints(SelectedPrefab);
    CountObjects();
    var scale = Scaling.Get().Vec3;
    Helper.GetPlayer().SetupPlacementGhost();
    Scaling.Set(scale);
  }
  public void ZoopRight(string offset)
  {
    if (BaseObjects.Count == 0) return;
    if (ZoopsX < 0)
    {
      RemoveChildX();
      ZoopsX += 1;
    }
    else
    {
      ZoopsX += 1;
      AddChildX(offset);
    }
    ZoopPostprocess();
  }
  public void ZoopLeft(string offset)
  {
    if (BaseObjects.Count == 0) return;
    if (ZoopsX > 0)
    {
      RemoveChildX();
      ZoopsX -= 1;
    }
    else
    {
      ZoopsX -= 1;
      AddChildX(offset);
    }
    ZoopPostprocess();
  }
  public void ZoopUp(string offset)
  {
    if (BaseObjects.Count == 0) return;
    if (ZoopsY < 0)
    {
      RemoveChildY();
      ZoopsY += 1;
    }
    else
    {
      ZoopsY += 1;
      AddChildY(offset);
    }
    ZoopPostprocess();
  }
  public void ZoopDown(string offset)
  {
    if (BaseObjects.Count == 0) return;
    if (ZoopsY > 0)
    {
      RemoveChildY();
      ZoopsY -= 1;
    }
    else
    {
      ZoopsY -= 1;
      AddChildY(offset);
    }
    ZoopPostprocess();
  }
  public void ZoopForward(string offset)
  {
    if (BaseObjects.Count == 0) return;
    if (ZoopsZ < 0)
    {
      RemoveChildZ();
      ZoopsZ += 1;
    }
    else
    {
      ZoopsZ += 1;
      AddChildZ(offset);
    }
    ZoopPostprocess();
  }
  public void ZoopBackward(string offset)
  {
    if (BaseObjects.Count == 0) return;
    if (ZoopsZ > 0)
    {
      RemoveChildZ();
      ZoopsZ -= 1;
    }
    else
    {
      ZoopsZ -= 1;
      AddChildZ(offset);
    }
    ZoopPostprocess();
  }

  private int Sign(int value) => value >= 0 ? 1 : -1;
}
