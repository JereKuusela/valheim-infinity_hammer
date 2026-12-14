using System;
using System.Collections.Generic;
using System.Linq;
using Data;
using ServerDevcommands;
using Service;
using UnityEngine;
using WorldEditCommands;
namespace InfinityHammer;

public class HammerSelect
{
  private static int WearNumber(Wear wear)
  {
    if (wear == Wear.Broken) return 0;
    if (wear == Wear.Damaged) return 1;
    if (wear == Wear.Healthy) return 2;
    return -1;
  }
  private static int GrowthNumber(Growth growth)
  {
    if (growth == Growth.Healthy) return 0;
    if (growth == Growth.Unhealthy) return 1;
    if (growth == Growth.HealthyGrown) return 2;
    if (growth == Growth.UnhealthyGrown) return 3;
    return -1;
  }
  private static int FallNumber(Fall fall)
  {
    if (fall == Fall.Off) return 0;
    if (fall == Fall.Terrain) return 1;
    if (fall == Fall.Solid) return 2;
    return -1;
  }

  private static void PrintSelected(Terminal terminal, GameObject obj)
  {
    if (Configuration.DisableSelectMessages) return;
    var scale = obj.transform.localScale;
    var view = obj.GetComponent<ZNetView>();
    var name = Utils.GetPrefabName(obj.gameObject);
    if (view && view.m_syncInitialScale)
    {
      if (scale.x == scale.y && scale.y == scale.z)
        HammerHelper.Message(terminal, $"Selected {name} (size {scale.y:P0}).");
      else
        HammerHelper.Message(terminal, $"Selected {name} (scale {scale:F2}).");
    }
    else
      HammerHelper.Message(terminal, $"Selected {name}.");
  }
  private static ZNetView GetCenter(ZNetView[] views, HammerParameters pars)
  {
    var hovered = Selector.GetHovered(Configuration.Range, pars.Included, pars.Ignored);
    if (hovered && views.Contains(hovered)) return hovered!;
    if (!Configuration.UnfreezeOnSelect && Position.Override is Vector3 frozen)
    {
      var view = views.FirstOrDefault(v => Vector3.Distance(v.transform.position, frozen) < 0.01f);
      if (view) return view;
    }
    Bounds bounds = new(views[0].transform.position, Vector3.zero);
    foreach (var view in views) bounds.Encapsulate(view.transform.position);
    var sorted = views.OrderBy(v => Utils.DistanceXZ(v.transform.position, bounds.center)).ToArray();
    var nearest = sorted[0];
    return sorted.Where(v => Utils.DistanceXZ(v.transform.position, nearest.transform.position) <= 1f)
      .OrderBy(v => Mathf.Round(v.transform.position.y * 100f)).First();
  }
  public HammerSelect()
  {
    List<string> Wears = [
      "default",
      "broken",
      "damaged",
      "healthy"
    ];
    List<string> Growths = [
      "big",
      "big_bad",
      "default",
      "small",
      "small_bad"
    ];
    List<string> Falls = [
      "off",
      "solid",
      "terrain"
    ];
    List<string> False = [
      "false",
    ];
    Dictionary<string, Func<int, List<string>>> namedFetchers = new() {
      { "scale", index => ParameterInfo.Scale("scale", "Size of the object (if the object can be scaled).", index) },
      { "level", index => ParameterInfo.Create("level", "number", "Creature level (stars + 1).") },
      { "stars", index => ParameterInfo.Create("stars", "number", "Creature stars (level - 1).") },
      { "text", index => ParameterInfo.Create("text", "string", "Sign text (_ for spaces).") },
      { "health", index => ParameterInfo.Create("health", "number", "Overrides the health.") },
      { "freeze", index => ParameterInfo.Create("freeze", "key", "Freezes in the place if the key is down. Use without = to enable.") },
      { "pick", index => ParameterInfo.Create("pick", "key", "Picks up the selection if the key is down. Use without = to enable.") },
      { "connect", index => ParameterInfo.Create("connect", "key", "Selects whole building if the key is down. Use without = to enable.") },
      { "angle", index => ParameterInfo.Create("angle", "degrees", "Direction of the rectangle when used with <color=yellow>rect</color>.") },
      { "circle", index => ParameterInfo.CreateWithMinMax("circle", "number", "Radius of the selected area.") },
      { "from", index => ParameterInfo.XZY("from", "Overrides the player position when doing an area selection", index) },
      { "height", index => ParameterInfo.Create("height", "number", "Height of the selected area from the center position (down if negative).") },
      { "rect", index => index == 0 ? ParameterInfo.Create("rect=<color=yellow>size</color> or rect=<color=yellow>width</color>,depth", "Size of the selected area.")
        : index == 1 ? ParameterInfo.Create("rect=width,<color=yellow>depth</color>", "Size of the selected area.") : ParameterInfo.None },
      { "include", index => ParameterInfo.ObjectIds },
      { "ignore", index => ParameterInfo.ObjectIds },
      { "id", index => ParameterInfo.ObjectIds },
      { "type", index => ParameterInfo.Components },
      { "data", index => DataLoading.DataKeys },
      { "terrain", index => ParameterInfo.Create("terrain", "meters", "Includes terrain height with an extra radius. Use without = to use only the configured offset.") },
      { "paint", index => ParameterInfo.Create("paint", "meters", "Includes terrain paint with an extra radius. Use without = to use only the configured offset.") },
      { "smooth", index => ParameterInfo.Create("Terrain smooth (0.0-1.0) for height or height,paint.") },
    };
    if (InfinityHammer.StructureTweaks)
    {
      namedFetchers["wear"] = index => Wears;
      namedFetchers["fall"] = index => Falls;
      namedFetchers["growth"] = index => Growths;
      namedFetchers["show"] = index => False;
      namedFetchers["collision"] = index => False;
      namedFetchers["interact"] = index => False;
      namedFetchers["restrict"] = index => False;
    }
    List<string> named = [.. namedFetchers.Keys, "connect=", "freeze=", "paint=", "pick=", "terrain="];
    named.Sort();
    AutoComplete.Register("hammer", (index, subIndex) =>
    {
      if (index == 0) return ParameterInfo.ObjectIds;
      return named;
    }, namedFetchers);
    Helper.Command("hammer", "[object id] - Selects the object to be placed (the hovered object by default).", (args) =>
    {
      HammerParameters pars = new(args);
      ZNetView[] views = [];
      var pieceName = "";
      if (pars.Radius != null)
        views = Selector.GetNearby(pars.Included, pars.Components, pars.Ignored, pars.Position, pars.Radius, pars.Height);
      else if (pars.Width != null && pars.Depth != null)
        views = Selector.GetNearby(pars.Included, pars.Components, pars.Ignored, pars.Position, pars.Angle, pars.Width, pars.Depth, pars.Height);
      else if (args.Length > 1 && !args[1].Contains("=") && !pars.Connect && !pars.Pick && !pars.Freeze && args[1].ToLower() is not ("terrain" or "paint"))
      {
        var obj = ZNetScene.instance.GetPrefab(args[1]) ?? throw new InvalidOperationException("Object not found.");
        pieceName = obj.name;
        views = [obj.GetComponent<ZNetView>()];
      }
      else
      {
        var hovered = Selector.GetHovered(Configuration.Range, pars.Included, pars.Ignored) ?? throw new InvalidOperationException("Nothing is being hovered.");
        if (pars.Connect)
          views = Selector.GetConnected(hovered, pars.Included, pars.Ignored);
        else
          views = [hovered];
      }
      if (views.Length == 0) return;
      if (views.Length > 1 && Configuration.CenterPiece != CenterPieceMode.Legacy)
      {
        var center = GetCenter(views, pars);
        views = views.OrderBy(view => view != center).ToArray();
      }

      // Add marked pieces to the selection
      var markedViews = HammerMark.GetMarkedAsViews().Where(view => !views.Contains(view)).ToArray();
      if (markedViews.Length > 0)
      {
        var combinedViews = new List<ZNetView>(views);
        combinedViews.AddRange(markedViews);
        views = combinedViews.ToArray();
        HammerMark.ClearMarked();
        HammerHelper.Message(args.Context, $"Including {markedViews.Length} marked pieces in selection.");
      }

      HammerHelper.Init(pieceName);
      DataEntry? extraData = pars.Data == null ? null : DataHelper.Get(pars.Data);
      if (pars.Health.HasValue)
      {
        extraData ??= new();
        extraData.Set(ZDOVars.s_health, pars.Health.Value);
      }
      if (pars.Level.HasValue)
      {
        extraData ??= new();
        extraData.Set(ZDOVars.s_level, pars.Level.Value);
      }
      if (pars.Growth != Growth.Default)
      {
        extraData ??= new();
        extraData.Set(Hashes.Growth, GrowthNumber(pars.Growth));
        extraData.Set(ZDOVars.s_plantTime, DateTime.MaxValue.Ticks / 2L);
      }
      if (pars.Wear != Wear.Default)
      {
        extraData ??= new();
        extraData.Set(Hashes.Wear, WearNumber(pars.Wear));
      }
      if (pars.Fall != Fall.Default)
      {
        extraData ??= new();
        extraData.Set(Hashes.Fall, FallNumber(pars.Fall));
      }
      if (!pars.Collision)
      {
        extraData ??= new();
        extraData.Set(Hashes.Collision, false);
      }
      if (!pars.Show)
      {
        extraData ??= new();
        extraData.Set(Hashes.Render, false);
      }
      if (!pars.Restrict)
      {
        extraData ??= new();
        extraData.Set(Hashes.Restrict, false);
      }
      if (!pars.Interact)
      {
        extraData ??= new();
        extraData.Set(Hashes.Interact, false);
      }
      if (pars.Text != null)
      {
        extraData ??= new();
        extraData.Set(Hashes.Text, pars.Text);
      }

      TerrainHeight? terrainHeightInfo = null;
      TerrainPaint? terrainPaintInfo = null;
      var includeTerrainHeight = pars.Terrain.HasValue || Configuration.IncludeTerrainHeight;
      var includeTerrainPaint = pars.Paint.HasValue || Configuration.IncludeTerrainPaint;
      if (includeTerrainHeight || includeTerrainPaint)
      {
        var terrainRange = (pars.Terrain ?? 0) + Configuration.BlueprintTerrainHeightOffset;
        var paintRange = (pars.Paint ?? 0) + Configuration.BlueprintTerrainPaintOffset;
        var terrainNodeSpacing = Configuration.BlueprintTerrainNodeSpacing;
        var paintNodeSpacing = Configuration.BlueprintPaintNodeSpacing;

        Vector3 centerPos = views[0].transform.position;
        // Multiple selections use an unrotated wrapper whose origin is the first object.
        // Keep terrain in the same reference frame as that placement root.
        Quaternion centerRot = views.Length == 1 ? views[0].transform.rotation : Quaternion.identity;
        Vector3 searchPos = centerPos;
        if (pars.Radius != null || (pars.Width != null && pars.Depth != null))
          searchPos = pars.Position;

        var collectHeight = includeTerrainHeight;
        var collectPaint = includeTerrainPaint;
        if (pars.Width != null && pars.Depth != null)
        {
          var terrainWidth = pars.Width.Min == pars.Width.Max ? new Range<float>(pars.Width.Max + terrainRange) : new Range<float>(pars.Width.Min, pars.Width.Max + terrainRange);
          var terrainDepth = pars.Depth.Min == pars.Depth.Max ? new Range<float>(pars.Depth.Max + terrainRange) : new Range<float>(pars.Depth.Min, pars.Depth.Max + terrainRange);
          var paintWidth = pars.Width.Min == pars.Width.Max ? new Range<float>(pars.Width.Max + paintRange) : new Range<float>(pars.Width.Min, pars.Width.Max + paintRange);
          var paintDepth = pars.Depth.Min == pars.Depth.Max ? new Range<float>(pars.Depth.Max + paintRange) : new Range<float>(pars.Depth.Min, pars.Depth.Max + paintRange);

          if (includeTerrainHeight)
            terrainHeightInfo = TerrainInfo.CollectTerrainHeightInRect(centerPos, centerRot, searchPos, terrainWidth, terrainDepth, pars.Angle, terrainNodeSpacing);
          if (includeTerrainPaint)
            terrainPaintInfo = TerrainInfo.CollectTerrainPaintInRect(centerPos, centerRot, searchPos, paintWidth, paintDepth, pars.Angle, paintNodeSpacing);
        }
        else
        {
          var terrainRadius = new Range<float>(Mathf.Max(1f, terrainRange));
          var paintRadius = new Range<float>(Mathf.Max(1f, paintRange));
          if (pars.Radius != null)
          {
            terrainRadius = pars.Radius.Min == pars.Radius.Max ? new Range<float>(pars.Radius.Max + terrainRange) : new Range<float>(pars.Radius.Min, pars.Radius.Max + terrainRange);
            paintRadius = pars.Radius.Min == pars.Radius.Max ? new Range<float>(pars.Radius.Max + paintRange) : new Range<float>(pars.Radius.Min, pars.Radius.Max + paintRange);
          }

          if (includeTerrainHeight)
            terrainHeightInfo = TerrainInfo.CollectTerrainHeightInRadius(centerPos, centerRot, searchPos, terrainRadius, terrainNodeSpacing);
          if (includeTerrainPaint)
            terrainPaintInfo = TerrainInfo.CollectTerrainPaintInRadius(centerPos, centerRot, searchPos, paintRadius, paintNodeSpacing);
        }
        if (terrainHeightInfo != null)
          terrainHeightInfo.Smooth = pars.HeightSmooth ?? Configuration.BlueprintTerrainHeightSmooth;
        if (terrainPaintInfo != null)
          terrainPaintInfo.Smooth = pars.PaintSmooth ?? Configuration.BlueprintTerrainPaintSmooth;
      }
      ObjectSelection selection = views.Length == 1
        ? new(views[0], pars.Pick, pars.Scale, extraData, terrainHeightInfo, terrainPaintInfo)
        : new(views, pars.Pick, pars.Scale, extraData, terrainHeightInfo, terrainPaintInfo);
      var ghost = Selection.CreateGhost(selection);
      Hammer.SelectEmpty();
      if (pars.Freeze) Position.Freeze(views.Length > 0 ? views[0].transform.position : Helper.GetPlayer().transform.position);
      if (pars.Pick)
      {
        UndoHelper.BeginAction();
        foreach (var view in views)
          UndoHelper.AddRemoveAction(view.GetZDO());
        foreach (var view in views)
          HammerHelper.RemoveZDO(view.GetZDO());
        UndoHelper.EndAction();
      }
      PrintSelected(args.Context, ghost);
    });
  }

}
