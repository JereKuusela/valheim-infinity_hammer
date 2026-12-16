using System;
using System.Globalization;
using System.Linq;
using ServerDevcommands;
namespace InfinityHammer;

public enum ZoopMode
{
  Straight,
  Curve
}
public class HammerZoopModeCommand
{
  private static string Name(ZoopMode mode)
  {
    if (mode != ZoopMode.Curve) return mode.ToString();
    var angle = Configuration.ZoopCurveAngle;
    var count = angle == 0f ? "" : $", {(360f / Math.Abs(angle)).ToString("0.#", CultureInfo.InvariantCulture)} per circle";
    return $"Curve ({angle.ToString("0.##", CultureInfo.InvariantCulture)}°{count})";
  }
  private static void Set(ZoopMode mode)
  {
    ObjectSelection.ZoopMode = mode;
    if (Selection.Get() is ObjectSelection selected)
      selected.ZoopRefresh();
    if (Configuration.DisableMessages) return;
    Helper.GetPlayer().Message(MessageHud.MessageType.Center, $"Zoop Mode: {Name(mode)}");
  }
  public HammerZoopModeCommand()
  {
    var modes = Enum.GetNames(typeof(ZoopMode)).ToList();
    AutoComplete.Register("hammer_zoop_mode", (int index) =>
    {
      if (index == 0) return modes;
      if (index == 1) return ParameterInfo.Create("Degrees that each zoop turns in the curve mode. Negative value curves the other way.");
      return ParameterInfo.None;
    });
    Helper.Command("hammer_zoop_mode", "[mode] [angle] - Cycles or sets the zoop mode.", (args) =>
    {
      var mode = (ZoopMode)(((int)ObjectSelection.ZoopMode + 1) % modes.Count);
      if (args.Length > 1)
      {
        var index = modes.FindIndex(name => name.Equals(args[1], StringComparison.OrdinalIgnoreCase));
        if (index < 0) throw new InvalidOperationException("Invalid mode.");
        mode = (ZoopMode)index;
      }
      if (args.Length > 2)
        Configuration.configZoopCurveAngle.Value = Parse.Float(args[2]).ToString(CultureInfo.InvariantCulture);
      Set(mode);
    });
    AutoComplete.Register("hammer_zoop_angle", (int index) =>
    {
      if (index == 0) return ParameterInfo.Create("Multiplier for the zoop curve angle. Negative direction divides instead.");
      return ParameterInfo.None;
    });
    Helper.Command("hammer_zoop_angle", "[multiplier=2] - Multiplies the zoop curve angle in the curve mode.", (args) =>
    {
      if (ObjectSelection.ZoopMode != ZoopMode.Curve) return;
      var multiplier = args.Length > 1 ? Parse.Float(args[1], 2f) : 2f;
      if (Parse.Direction(args.Args, 2) < 0) multiplier = 1f / multiplier;
      Configuration.configZoopCurveAngle.Value = (Configuration.ZoopCurveAngle * multiplier).ToString(CultureInfo.InvariantCulture);
      Set(ZoopMode.Curve);
    });
    AutoComplete.Register("hammer_zoop_gap", (int index) =>
    {
      if (index == 0) return ParameterInfo.Create("Meters added to the zoop gap. Negative direction removes instead.");
      return ParameterInfo.None;
    });
    Helper.Command("hammer_zoop_gap", "[meters=0.5] - Changes the gap between zooped objects.", (args) =>
    {
      var meters = args.Length > 1 ? Parse.Float(args[1], 0.5f) : 0.5f;
      if (Parse.Direction(args.Args, 2) < 0) meters = -meters;
      Configuration.configZoopGap.Value = (Configuration.ZoopGap + meters).ToString(CultureInfo.InvariantCulture);
      if (Selection.Get() is ObjectSelection selected)
        selected.ZoopRefresh();
      HammerHelper.Message(args.Context, $"Zoop gap set to {Configuration.ZoopGap.ToString("F1", CultureInfo.InvariantCulture)}.");
    });
  }
}
