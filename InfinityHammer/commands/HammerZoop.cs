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
  private Vector3 ZoopOrigin = new();
  private readonly Dictionary<Vector3Int, GameObject> Zoops = [];
  public void ZoopReset()
  {
    foreach (var zoop in Zoops.Values.ToList())
    {
      if (zoop)
        RemoveObject(zoop);
    }
    ZoopsX = 0;
    ZoopsY = 0;
    ZoopsZ = 0;
    ZoopOffset = new();
    ZoopOrigin = new();
    Zoops.Clear();
    ZoopPostprocess();
  }
  private void RemoveChildSub(Vector3Int index)
  {
    RemoveObject(Zoops[index]);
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
    var basePrefab = BasePrefab;
    if (Zoops.Count == 0)
      ZoopOrigin = UsesSelectionRoot ? basePrefab.transform.localPosition : Vector3.zero;
    var pos = ZoopOrigin + GetOffset(index);
    Zoops[index] = AddObject(basePrefab.GetComponent<ZNetView>(), pos);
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
  private Vector3 GetOffset(Vector3Int index)
  {
    var offset = ZoopOffset;
    offset.x *= index.x;
    offset.y *= index.y;
    offset.z *= index.z;
    return offset;
  }
  private GameObject BasePrefab
  {
    get
    {
      if (Zoops.Count > 0)
        return Zoops.First().Value;
      if (UsesSelectionRoot && Objects.Count == 1)
        return Snapping.GetChildren(SelectedPrefab).FirstOrDefault() ?? SelectedPrefab;
      return SelectedPrefab;
    }
  }
  private Vector3 PrefabScale => GetPrefabScale(Utils.GetPrefabName(BasePrefab).GetStableHashCode());
  private void UpdateOffsetX(string offset)
  {
    var size = HammerHelper.ParseSize(BasePrefab, offset);
    ZoopOffset.x = size.x / PrefabScale.x;
  }
  private void UpdateOffsetY(string offset)
  {
    var size = HammerHelper.ParseSize(BasePrefab, offset);
    ZoopOffset.y = size.y / PrefabScale.y;
  }
  private void UpdateOffsetZ(string offset)
  {
    var size = HammerHelper.ParseSize(BasePrefab, offset);
    ZoopOffset.z = size.z / PrefabScale.z;
  }
  private void ZoopPostprocess()
  {
    CountObjects();
    var scale = Scaling.Get().Vec3;
    Helper.GetPlayer().SetupPlacementGhost();
    Scaling.Set(scale);
  }
  public void ZoopRight(string offset)
  {
    if (!BasePrefab) return;
    if (Objects.Count > 1 && ZoopsX == 0 && ZoopsY == 0 && ZoopsZ == 0) return;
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
    if (!BasePrefab) return;
    if (Objects.Count > 1 && ZoopsX == 0 && ZoopsY == 0 && ZoopsZ == 0) return;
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
    if (!BasePrefab) return;
    if (Objects.Count > 1 && ZoopsX == 0 && ZoopsY == 0 && ZoopsZ == 0) return;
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
    if (!BasePrefab) return;
    if (Objects.Count > 1 && ZoopsX == 0 && ZoopsY == 0 && ZoopsZ == 0) return;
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
    if (!BasePrefab) return;
    if (Objects.Count > 1 && ZoopsX == 0 && ZoopsY == 0 && ZoopsZ == 0) return;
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
    if (!BasePrefab) return;
    if (Objects.Count > 1 && ZoopsX == 0 && ZoopsY == 0 && ZoopsZ == 0) return;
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
