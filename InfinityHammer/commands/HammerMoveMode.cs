using System;
using System.Globalization;
using System.Linq;
using ServerDevcommands;
using UnityEngine;
namespace InfinityHammer;

public class HammerMoveModeCommand
{
  private static readonly string[] Compass = ["N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW"];
  private static string Name(MoveMode mode)
  {
    if (mode == MoveMode.Hybrid) return "Default (Hybrid)";
    if (mode != MoveMode.Player) return mode.ToString();
    var degrees = Mathf.Round(100f * Position.PlayerYaw) / 100f % 360f;
    var compass = Compass[Mathf.RoundToInt(Position.PlayerYaw / 22.5f) % Compass.Length];
    return $"Player ({compass} {degrees.ToString("0.##", CultureInfo.InvariantCulture)}°)";
  }
  public HammerMoveModeCommand()
  {
    var modes = Enum.GetNames(typeof(MoveMode)).ToList();
    AutoComplete.Register("hammer_move_mode", (int index) => index == 0 ? modes : ParameterInfo.None);
    Helper.Command("hammer_move_mode", "[mode] - Cycles or sets the direction mode of the placement offset.", (args) =>
    {
      var ghost = HammerHelper.GetPlacementGhost();
      var mode = (MoveMode)(((int)Position.Mode + 1) % modes.Count);
      if (args.Length > 1)
      {
        var index = modes.FindIndex(name => name.Equals(args[1], StringComparison.OrdinalIgnoreCase));
        if (index < 0) throw new InvalidOperationException("Invalid mode.");
        mode = (MoveMode)index;
      }
      Position.SetMode(mode, ghost.transform.rotation);
      MoveArrow.Show(ghost);
      if (Configuration.DisableMessages) return;
      Helper.GetPlayer().Message(MessageHud.MessageType.Center, $"Move Direction: {Name(mode)}");
    });
  }
}
