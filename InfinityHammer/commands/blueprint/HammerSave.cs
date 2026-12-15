using System.Collections.Generic;
using System.IO;
using System.Linq;
using Data;
using ServerDevcommands;
using UnityEngine;
namespace InfinityHammer;


public class HammerSaveCommand : TextReceiver
{

  private static string GetExtraInfo(GameObject obj, DataEntry data)
  {
    Dictionary<string, string> pars = [];
    var info = "";
    if (data.TryGetString(pars, ZDOVars.s_text, out var text))
      info = text;
    if (data.TryGetString(pars, ZDOVars.s_tamedName, out var name))
      info = name;
    if (data.TryGetString(pars, ZDOVars.s_tag, out var tag))
      info = tag;
    if (obj.GetComponent<ItemStand>() && HammerHelper.TryGetName(data, ZDOVars.s_item, out var item))
    {
      var variant = data.TryGetInt(pars, ZDOVars.s_variant, out var v) ? v : 0;
      var quality = data.TryGetInt(pars, ZDOVars.s_quality, out var q) ? q : 1;
      var orientation = data.TryGetInt(pars, ZDOVars.s_type, out var t) ? t : 0;
      if (quality != 1 || orientation != 0)
        info = $"{item}:{variant}:{quality}:{orientation}";
      else if (variant != 0)
        info = $"{item}:{variant}";
      else
        info = $"{item}";
    }
    if (obj.TryGetComponent<ArmorStand>(out var armorStand))
    {
      info = $"{armorStand.m_pose}:";
      info += $"{armorStand.m_slots.Count}:";
      var slots = armorStand.m_slots.Select(slot => $"{HammerHelper.ConvertHashToName(slot.m_visualHash)}:{slot.m_visualVariant}");
      info += string.Join(":", slots);
    }
    return info;
  }
  private static Blueprint BuildBluePrint(Player player, GameObject obj, string centerPiece, string snapPiece, bool saveData)
  {
    Blueprint bp = new(Utils.GetPrefabName(obj))
    {
      Creator = player.GetPlayerName(),
      Rotation = HammerHelper.GetPlacementGhost().transform.rotation.eulerAngles,
      CenterPiece = Configuration.BlueprintCenterPiece,
    };
    var piece = obj.GetComponent<Piece>();
    if (piece)
    {
      bp.Name = Localization.instance.Localize(piece.m_name);
    }
    if (Selection.Get() is not ObjectSelection selection) return bp;
    if (selection.TerrainHeightInfo != null)
      bp.TerrainHeight = selection.TerrainHeightInfo.Clone();
    if (selection.TerrainPaintInfo != null)
      bp.TerrainPaint = selection.TerrainPaintInfo.Clone();
    var objects = Snapping.GetChildren(obj);
    Dictionary<string, string> pars = [];
    if (!selection.UsesSelectionRoot)
    {
      AddSingleObject(bp, pars, obj, saveData);
      // Snap points are sort of useful for single objects.
      // Since single objects should just have custom data but otherwise the original behavior.
      var snaps = Snapping.GetSnapPoints(obj);
      foreach (var snap in snaps)
        bp.SnapPoints.Add(new(snap.transform.localPosition, Quaternion.identity));
    }
    else
    {
      var i = 0;
      foreach (var tr in objects)
      {
        if (snapPiece != "" && Utils.GetPrefabName(tr) == snapPiece)
          bp.SnapPoints.Add(new(tr.transform.localPosition, Quaternion.identity));
        else
          AddObject(bp, pars, tr, saveData, i);
        i += 1;
      }
      if (snapPiece == "")
      {
        var snaps = Snapping.GetSnapPoints(obj);
        foreach (var snap in snaps)
          bp.SnapPoints.Add(new(snap.transform.localPosition, Quaternion.identity));
      }
    }
    var centerName = centerPiece == "" ? bp.CenterPiece : centerPiece;
    var center = bp.Objects.Where(o => o.Prefab == centerName).OrderBy(o => o.Pos.sqrMagnitude).FirstOrDefault();
    if (center != null)
    {
      bp.Objects.Remove(center);
      bp.Objects.Insert(0, center);
    }
    var offset = bp.Center(centerPiece, true);
    bp.Coordinates = player.m_placementGhost.transform.position - offset;
    return bp;
  }

  private static void AddSingleObject(Blueprint bp, Dictionary<string, string> pars, GameObject obj, bool saveData)
  {
    var name = Utils.GetPrefabName(obj);
    var save = saveData || Configuration.SavedObjectData.Contains(name.ToLowerInvariant());
    var data = save ? Blueprints.FilterObjectData(Selection.Get().GetData(), Configuration.RemoveCreatorData) : null;
    var info = data == null ? "" : GetExtraInfo(obj, data);
    bp.Objects.Add(new(name, Vector3.zero, Quaternion.identity, obj.transform.localScale, null, 1f) { Info = info, RawData = data?.GetBase64(pars) ?? "" });
  }
  private static void AddObject(Blueprint bp, Dictionary<string, string> pars, GameObject obj, bool saveData, int index = 0)
  {
    var name = Utils.GetPrefabName(obj);
    var save = saveData || Configuration.SavedObjectData.Contains(name.ToLowerInvariant());
    var data = save ? Blueprints.FilterObjectData(Selection.Get().GetData(index), Configuration.RemoveCreatorData) : null;
    var info = data == null ? "" : GetExtraInfo(obj, data);
    bp.Objects.Add(new(name, obj.transform.localPosition, obj.transform.localRotation, obj.transform.localScale, null, 1f) { Info = info, RawData = data?.GetBase64(pars) ?? "" });
  }
  private static string[] GetPlanBuildFile(Blueprint bp)
  {
    if (Configuration.SimplerBlueprints)
      return [
      $"#Center:{bp.CenterPiece}",
      $"#Pieces",
      .. bp.Objects.OrderBy(o => o.Prefab).Select(GetPlanBuildObject),
    ];

    var lines = new List<string>
    {
      $"#Name:{bp.Name}",
      $"#Creator:{bp.Creator}",
      $"#Description:{bp.Description}",
      $"#Category:InfinityHammer",
      $"#Center:{bp.CenterPiece}",
      $"#Coordinates:{HammerHelper.PrintXZY(bp.Coordinates)}",
      $"#Rotation:{HammerHelper.PrintYXZ(bp.Rotation)}",
      "#SnapPoints",
    };
    lines.AddRange(bp.SnapPoints.Select(snap => GetPlanBuildSnapPoint(snap.Pos)));
    lines.Add("#Pieces");
    lines.AddRange(bp.Objects.OrderBy(o => o.Prefab).Select(GetPlanBuildObject));

    if (bp.TerrainHeight != null)
    {
      lines.Add($"#TerrainHeight:{HammerHelper.PrintXZY(bp.TerrainHeight.CenterPosition)};{HammerHelper.Format(bp.TerrainHeight.CenterRotation.eulerAngles.y)};{HammerHelper.Format(bp.TerrainHeight.DistanceBetweenNodes)}");

      for (int z = 0; z < bp.TerrainHeight.Height; z++)
      {
        var heightRow = new List<string>();
        for (int x = 0; x < bp.TerrainHeight.Width; x++)
        {
          var height = bp.TerrainHeight.Get(x, z);
          heightRow.Add(height.HasValue ? HammerHelper.Format(height.Value) : "");
        }
        lines.Add(string.Join(";", heightRow));
      }
    }

    if (bp.TerrainPaint != null)
    {
      lines.Add($"#TerrainPaint:{HammerHelper.PrintXZY(bp.TerrainPaint.CenterPosition)};{HammerHelper.Format(bp.TerrainPaint.CenterRotation.eulerAngles.y)};{HammerHelper.Format(bp.TerrainPaint.DistanceBetweenNodes)}");
      for (int z = 0; z < bp.TerrainPaint.Height; z++)
      {
        var paintRow = new List<string>();
        for (int x = 0; x < bp.TerrainPaint.Width; x++)
        {
          var paint = bp.TerrainPaint.Get(x, z);
          if (paint.HasValue)
          {
            var c = paint.Value;
            paintRow.Add($"{HammerHelper.Format(c.r)}:{HammerHelper.Format(c.g)}:{HammerHelper.Format(c.b)}:{HammerHelper.Format(c.a)}");
          }
          else
          {
            paintRow.Add("");
          }
        }
        lines.Add(string.Join(";", paintRow));
      }
    }

    return lines.ToArray();
  }
  private static string GetPlanBuildSnapPoint(Vector3 pos)
  {
    var x = HammerHelper.Format(pos.x);
    var y = HammerHelper.Format(pos.y);
    var z = HammerHelper.Format(pos.z);
    return $"{x};{y};{z}";
  }
  private static string GetPlanBuildObject(BlueprintObject obj)
  {
    var name = obj.Prefab;
    var posX = HammerHelper.Format(obj.Pos.x);
    var posY = HammerHelper.Format(obj.Pos.y);
    var posZ = HammerHelper.Format(obj.Pos.z);
    var rotX = HammerHelper.Format(obj.Rot.x);
    var rotY = HammerHelper.Format(obj.Rot.y);
    var rotZ = HammerHelper.Format(obj.Rot.z);
    var rotW = HammerHelper.Format(obj.Rot.w);
    var scale = obj.Scale ?? Vector3.one;
    var scaleX = HammerHelper.Format(scale.x);
    var scaleY = HammerHelper.Format(scale.y);
    var scaleZ = HammerHelper.Format(scale.z);
    var info = obj.Info.Replace(";", "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
    var data = obj.RawData;
    return $"{name};;{posX};{posY};{posZ};{rotX};{rotY};{rotZ};{rotW};{info};{scaleX};{scaleY};{scaleZ};{data}";
  }

  public HammerSaveCommand()
  {
    Dictionary<string, System.Func<int, List<string>>> namedFetchers = new() {
      { "c", index => ParameterInfo.ObjectIds },
      { "center", index => ParameterInfo.ObjectIds },
      { "d", index => ["true", "false"] },
      { "data", index => ["true", "false"] },
      { "p", index => ["true", "false"] },
      { "profile", index => ["true", "false"] },
      { "s", index => ParameterInfo.ObjectIds },
      { "snap", index => ParameterInfo.ObjectIds },
    };
    List<string> named = [.. namedFetchers.Keys];
    named.Sort();
    AutoComplete.Register("hammer_save", index =>
    {
      if (index == 0) return HammerBlueprintCommand.GetBlueprints();
      return named;
    }, namedFetchers);
    Helper.Command("hammer_save", "[file name] [center=piece] [snap=piece] [data=true/false] [profile=true/false] - Saves the selection to a blueprint.", (args) =>
    {
      Args = args;
      Pars = new(args);
      if (Pars.Name != "")
        SaveBlueprint(args, Pars);
      else
        TextInput.instance.RequestText(this, "Name", 1000);
    });
  }

  HammerSavePars? Pars = null;
  Terminal.ConsoleEventArgs? Args = null;
  private void SaveBlueprint(Terminal.ConsoleEventArgs args, HammerSavePars pars)
  {
    if (pars.Name != "")
    {
      var player = Helper.GetPlayer();
      var ghost = HammerHelper.GetPlacementGhost();
      var bp = BuildBluePrint(player, ghost, pars.CenterPiece, pars.SnapPiece, pars.SaveData);
      var lines = GetPlanBuildFile(bp);
      var name = Path.GetFileNameWithoutExtension(pars.Name) + ".blueprint";
      var path = Path.Combine(pars.Profile ? Configuration.BlueprintLocalFolder : Configuration.BlueprintGlobalFolder, name);
      Directory.CreateDirectory(Path.GetDirectoryName(path));
      File.WriteAllLines(path, lines);
      args.Context.AddString($"Blueprint saved to {path.Replace("\\", "\\\\")} (pos: {HammerHelper.PrintXZY(bp.Coordinates)} rot: {HammerHelper.PrintYXZ(bp.Rotation)}).");
      // Use the serialized representation so immediate placement and a later reload
      // have identical terrain anchors, dimensions and numeric precision.
      var savedBlueprint = Blueprints.GetPlanBuild(new(bp.Name), lines) ?? throw new System.InvalidOperationException("The saved blueprint could not be read. See the log for details.");
      Selection.CreateGhost(new ObjectSelection(args.Context, savedBlueprint, Vector3.one));
    }
    Pars = null;
    Args = null;
  }

  public string GetText() => "";

  public void SetText(string text)
  {
    if (Pars == null || Args == null)
      return;
    Pars.Name = text;
    SaveBlueprint(Args, Pars);
    Pars = null;
    Args = null;
  }
}

public class HammerSavePars
{
  public string CenterPiece = Configuration.BlueprintCenterPiece;
  public string SnapPiece = Configuration.BlueprintSnapPiece;
  public bool SaveData = Configuration.SaveBlueprintData;
  public bool Profile = Configuration.SaveBlueprintsToProfile;
  public string Name = "";

  public HammerSavePars(Terminal.ConsoleEventArgs args)
  {
    var pars = args.Args.Skip(1).ToArray();
    for (int i = 0; i < pars.Length; i++)
    {
      var par = pars[i];
      var split = par.Split('=');
      if (split.Length < 2)
      {
        if (i == 0) Name = par;
        // Legacy support.
        if (i == 1) CenterPiece = par;
        if (i == 2) SnapPiece = par;
        continue;
      }
      if (split[0] == "center" || split[0] == "c")
        CenterPiece = split[1];
      if (split[0] == "snap" || split[0] == "s")
        SnapPiece = split[1];
      if (split[0] == "data" || split[0] == "d")
        SaveData = Parse.BoolNull(split[1]) ?? Configuration.SaveBlueprintData;
      if (split[0] == "profile" || split[0] == "p")
        Profile = Parse.BoolNull(split[1]) ?? Configuration.SaveBlueprintsToProfile;
    }
  }
}
