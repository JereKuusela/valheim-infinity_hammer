using ServerDevcommands;
using Service;
namespace InfinityHammer;

/// <summary>Lets other mods register tools. Safe to call at any time, re-registering an id updates the tool.</summary>
public static class ToolApi
{
  /// <summary>Registers a tool from yaml (same format as one entry in infinity_tools.yaml, without the id). Reflection friendly.</summary>
  public static void RegisterTool(string modId, string id, string equipment, string yaml)
  {
    var tool = Yaml.Deserialize<ToolData>(yaml, id);
    RegisterTool(modId, id, equipment, tool);
  }

  /// <summary>Equipment is only the default for when the tool is first added to the yaml. After that the user decides.</summary>
  public static void RegisterTool(string modId, string id, string equipment, ToolData tool)
  {
    if (string.IsNullOrEmpty(modId) || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(equipment))
    {
      Log.Error("Tool registration requires modId, id and equipment.");
      return;
    }
    if (string.IsNullOrEmpty(tool.name) || (string.IsNullOrEmpty(tool.command) && (tool.commands == null || tool.commands.Length == 0)))
    {
      Log.Error($"Tool {id} requires a name and a command.");
      return;
    }
    ToolManager.Register(modId, id, equipment, tool);
  }

  public static void UnregisterTool(string id) => ToolManager.Unregister(id);

  public static void UnregisterTools(string modId) => ToolManager.UnregisterAll(modId);
}
