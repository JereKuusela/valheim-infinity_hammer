using System;
using System.Collections.Generic;
using System.Linq;
using Data;
using HarmonyLib;
using ServerDevcommands;
using Service;
using UnityEngine;
namespace InfinityHammer;

[HarmonyPatch]
public class HammerMark
{
  [HarmonyPatch(typeof(Player), nameof(Player.UpdateWearNTearHover)), HarmonyPrefix]
  static bool HighlightSelected()
  {
    foreach (var wtr in MarkedPieces)
      wtr.Highlight();
    return MarkedPieces.Count == 0;
  }
  public static HashSet<WearNTear> MarkedPieces = [];

  public static void ClearMarked()
  {
    MarkedPieces.Clear();
  }

  public static ZNetView[] GetMarkedAsViews()
  {
    return [.. MarkedPieces
      .Where(piece => piece && piece.GetComponent<ZNetView>())
      .Select(piece => piece.GetComponent<ZNetView>())];
  }

  public HammerMark()
  {
    Dictionary<string, Func<int, List<string>>> namedFetchers = new() {
      { "connect", index => ParameterInfo.Create("connect", "key", "Selects whole building if the key is down. Use without = to enable.") },
      { "angle", index => ParameterInfo.Create("angle", "degrees", "Direction of the rectangle when used with <color=yellow>rect</color>.") },
      { "circle", index => ParameterInfo.CreateWithMinMax("circle", "number", "Radius of the selected area.") },
      { "from", index => ParameterInfo.XZY("from", "Overrides the player position when doing an area selection", index) },
      { "height", index => ParameterInfo.Create("height", "number", "Height of the selected area from the center position (down if negative).") },
      { "rect", index => index == 0 ? ParameterInfo.Create("rect=<color=yellow>size</color> or rect=<color=yellow>width</color>,depth", "Size of the selected area.")
        : index == 1 ? ParameterInfo.Create("rect=width,<color=yellow>depth</color>", "Size of the selected area.") : ParameterInfo.None },
      { "include", index => ParameterInfo.ObjectIds },
      { "ignore", index => ParameterInfo.ObjectIds },
      { "type", index => ParameterInfo.Components },
    };
    List<string> named = [.. namedFetchers.Keys, "connect="];
    named.Sort();
    AutoComplete.Register("hammer_mark", (index, subIndex) => named, namedFetchers);
    Helper.Command("hammer_mark", "- Marks the selected object for later selection.", (args) =>
    {
      HammerParameters pars = new(args);
      ZNetView[] views = [];
      if (pars.Radius != null)
        views = Selector.GetNearby(pars.Included, pars.Components, pars.Ignored, pars.Position, pars.Radius, pars.Height);
      else if (pars.Width != null && pars.Depth != null)
        views = Selector.GetNearby(pars.Included, pars.Components, pars.Ignored, pars.Position, pars.Angle, pars.Width, pars.Depth, pars.Height);
      else if (args.Length > 1 && !args[1].Contains("=") && !pars.Connect && !pars.Pick && !pars.Freeze)
      {
        var obj = ZNetScene.instance.GetPrefab(args[1]) ?? throw new InvalidOperationException("Object not found.");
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
      var wtrs = views.Select(view => view.GetComponent<WearNTear>()).Where(wtr => wtr).ToArray();
      if (wtrs.Length == 0) return;
      bool allMarked = wtrs.All(wtr => MarkedPieces.Contains(wtr));
      if (allMarked)
      {
        foreach (var wtr in wtrs)
        {
          wtr.ResetHighlight();
          MarkedPieces.Remove(wtr);
        }
        HammerHelper.Message(args.Context, $"Unmarked {wtrs.Length} pieces (total {MarkedPieces.Count})");
      }
      else
      {
        foreach (var wtr in wtrs)
        {
          MarkedPieces.Add(wtr);
          wtr.Highlight();
        }
        HammerHelper.Message(args.Context, $"Marked {wtrs.Length}  pieces (total {MarkedPieces.Count})");
      }

    });
  }
}