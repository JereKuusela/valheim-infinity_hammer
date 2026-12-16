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
      ObjectSelection.ZoopMode = mode;
      if (Selection.Get() is ObjectSelection selected)
        selected.ZoopRefresh();
      if (Configuration.DisableMessages) return;
      Helper.GetPlayer().Message(MessageHud.MessageType.Center, $"Zoop Mode: {Name(mode)}");
    });
  }
}
