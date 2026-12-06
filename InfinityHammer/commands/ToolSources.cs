using System;
using System.Collections.Generic;
using System.Linq;
using ServerDevcommands;

namespace InfinityHammer;

public class ToolSourcesCommand
{
  public ToolSourcesCommand()
  {
    Helper.Command("tool_enable", "[id] - Enables a tool or adds it from the sources.", args =>
    {
      Helper.ArgsCheck(args, 2, "Missing the tool id.");
      HammerHelper.Message(args.Context, ToolManager.Enable(args[1]));
    });
    AutoComplete.Register("tool_enable", (int index, int subIndex) => index == 0 ? GetIds() : ParameterInfo.None);
    Helper.Command("tool_disable", "[id] - Disables a tool. Server tools are removed from the yaml file.", args =>
    {
      Helper.ArgsCheck(args, 2, "Missing the tool id.");
      HammerHelper.Message(args.Context, ToolManager.Disable(args[1]));
    });
    AutoComplete.Register("tool_disable", (int index, int subIndex) => index == 0 ? GetIds() : ParameterInfo.None);
    Helper.Command("tool_sources", "[filter] - Lists tools from mods and the server.", args =>
    {
      var filter = args.Length > 1 ? args[1] : "";
      if (!ToolSync.RequestCatalog(() => Print(args.Context, filter)))
        Print(args.Context, filter);
    });
    AutoComplete.Register("tool_sources", (int index, int subIndex) => index == 0 ? ParameterInfo.Create("Filter text (optional)") : ParameterInfo.None);
  }

  private static List<string> GetIds() => [.. ToolManager.GetSources().Select(s => s.Id)];

  private static void Print(Terminal context, string filter)
  {
    var sources = ToolManager.GetSources()
      .Where(s => filter == "" || s.Id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 || s.Data.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
      .OrderBy(s => s.Origin).ThenBy(s => s.Id).ToList();
    foreach (var s in sources)
      context.AddString($"{s.Id} ({s.Origin}, {s.Equipment}): {s.Data.name}, {(s.Enabled ? "enabled" : "disabled")}");
    if (sources.Count == 0) context.AddString("No tools found.");
  }
}
