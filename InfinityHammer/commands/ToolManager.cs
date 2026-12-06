using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using ServerDevcommands;
using Service;
namespace InfinityHammer;

[HarmonyPatch]
public class ToolManager
{
  public const string CmdMod1 = "<mod1>";
  public const string CmdMod2 = "<mod2>";
  public const string CmdAlt = "<alt>";
  public static string DefaultFile = "infinity_tools.yaml";
  public static string Folder = "tools";
  public static string Pattern = "infinity_tools*.yaml";

  public const string DefaultModId = "infinity_hammer";
  public const string ServerOrigin = "server";
  // Outside the tools folder because every file there is loaded as tools.
  public static string SourcesFile = "infinity_tool_sources.yaml";
  public static string ServerSourcesFile = "infinity_tool_sources_server.yaml";

  private class Registered(string modId, string equipment, ToolData data)
  {
    public string ModId = modId;
    public string Equipment = equipment;
    public ToolData Data = data;
  }
  private class Entry(string file, string equipment, ToolData data)
  {
    public string File = file;
    public string Equipment = equipment;
    public ToolData Data = data;
  }
  private static readonly Dictionary<string, Registered> Registry = new(StringComparer.OrdinalIgnoreCase);
  // Server definitions of enabled tools, cached in the sources file for offline use.
  private static readonly Dictionary<string, Registered> ServerRegistry = new(StringComparer.OrdinalIgnoreCase);
  private static readonly Dictionary<string, int> ServerHashes = new(StringComparer.OrdinalIgnoreCase);
  // Entries as written in the files (plus ones added in memory).
  private static readonly List<Entry> Raw = [];
  private static bool Initialized = false;
  private static bool Pending = false;

  public static void Initialize()
  {
    CreateAlias();
    Yaml.ConsolidateDefaultFile(Paths.ConfigPath, Folder, DefaultFile);
    RegisterDefaults();
    LoadSources();
    FromFiles();
    Initialized = true;
    SetupWatcher();
  }

  private static void RegisterDefaults()
  {
    var data = Yaml.Deserialize<Dictionary<string, List<ToolData>>>(InitialData.Get(), "InitialData");
    foreach (var kvp in data)
      foreach (var tool in kvp.Value)
        Register(DefaultModId, tool.id, kvp.Key, tool);
  }

  internal static void Register(string modId, string id, string equipment, ToolData tool)
  {
    var data = tool.Clone();
    data.id = id;
    Registry[id] = new(modId, equipment.ToLowerInvariant(), data);
    RequestSync();
  }
  internal static void Unregister(string id)
  {
    if (Registry.Remove(id)) RequestSync();
  }
  internal static void UnregisterAll(string modId)
  {
    var ids = Registry.Where(kvp => kvp.Value.ModId == modId).Select(kvp => kvp.Key).ToList();
    foreach (var id in ids) Registry.Remove(id);
    if (ids.Count > 0) RequestSync();
  }
  // Batches changes so many updates in one frame cause a single rebuild.
  public static void RequestSync()
  {
    if (Initialized) Pending = true;
  }
  public static void Flush()
  {
    if (!Pending) return;
    Pending = false;
    Sync();
  }

  private static void CreateAlias()
  {
    var pars = "from=<x>,<z>,<y> circle=<r>-<r2> angle=<a> rect=<w>-<w2>,<d>";
    var parsTo = "to=<x>,<z>,<y> circle=<r>-<r2> rect=<w>-<w2>,<d>";
    var sub = ServerDevcommands.Settings.Substitution;
    AliasManager.AddAlias("tool_terrain", $"terrain {pars}");
    AliasManager.AddAlias("t_t", "tool tool_terrain");
    AliasManager.AddAlias("tool_object", $"object {pars} height=<h> ignore=<ignore> id=<include>");
    AliasManager.AddAlias("t_o", "tool tool_object");
    AliasManager.AddAlias("tool_spawn", $"spawn_object {sub} {pars}");
    AliasManager.AddAlias("t_s", "tool tool_spawn");
    AliasManager.AddAlias("tool_vegetation", $"spawn_vegetation {pars} ignore=<ignore> id=<include>");
    AliasManager.AddAlias("t_v", "tool tool_vegetation");
    AliasManager.AddAlias("tool_terrain_to", $"terrain {parsTo}");
    // Bit pointless but kept for legacy.
    AliasManager.AddAlias("tool_slope", "tool_terrain_to slope");
    AliasManager.AddAlias("tool_area", $"hammer {pars} height=<h> ignore=<ignore> id=<include>");
  }


  private static string GetFile(string modId)
  {
    var name = modId == DefaultModId ? DefaultFile : $"infinity_tools_{string.Concat(modId.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c))}.yaml";
    return Directory.Exists(Path.Combine(Paths.ConfigPath, Folder)) ? Path.Combine(Folder, name) : name;
  }

  private static void Write(string file)
  {
    var path = Path.Combine(Paths.ConfigPath, file);
    if (!Yaml.CanSave<Dictionary<string, List<ToolData>>>(path)) return;
    var data = new Dictionary<string, List<ToolData>>();
    foreach (var entry in Raw.Where(e => e.File == file))
    {
      if (!data.TryGetValue(entry.Equipment, out var list))
        data[entry.Equipment] = list = [];
      list.Add(entry.Data);
    }
    var yaml = Yaml.Serializer().Serialize(data);
    if (File.Exists(path) && File.ReadAllText(path) == yaml) return;
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    File.WriteAllText(path, yaml);
  }

  // Entry with both id and command defines the tool itself. On the server, these are sent to the clients.
  internal static bool IsDefinition(ToolData data) => !string.IsNullOrEmpty(data.id) && (!string.IsNullOrEmpty(data.command) || data.commands != null);
  private static bool IsReference(ToolData data) => !string.IsNullOrEmpty(data.id) && !IsDefinition(data);
  private static Registered? GetSource(string id) => ServerRegistry.TryGetValue(id, out var server) ? server : Registry.TryGetValue(id, out var reg) ? reg : null;

  // Only these fields are user controlled on a reference, the rest comes from the source.
  private static ToolData Merge(ToolData user, ToolData source)
  {
    var data = source.Clone();
    data.id = user.id;
    data.enabled = user.enabled;
    if (!string.IsNullOrEmpty(user.name)) data.name = user.name;
    if (!string.IsNullOrEmpty(user.index)) data.index = user.index;
    if (user.tabIndex != null) data.tabIndex = user.tabIndex;
    if (!string.IsNullOrEmpty(user.rowBreak)) data.rowBreak = user.rowBreak;
    if (!string.IsNullOrEmpty(user.categories)) data.categories = user.categories;
    if (!string.IsNullOrEmpty(user.materials)) data.materials = user.materials;
    return data;
  }

  // Legacy files have full copies of the default tools. Convert them to references once.
  private static void Migrate(HashSet<string> dirty)
  {
    var defaults = Raw.Where(e => Yaml.IsDefaultFile(e.File, Folder, DefaultFile)).ToList();
    if (defaults.Count == 0 || defaults.Any(e => !string.IsNullOrEmpty(e.Data.id))) return;
    var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var entry in defaults)
    {
      var reg = Registry.Values.FirstOrDefault(r => r.ModId == DefaultModId && r.Equipment == entry.Equipment.ToLowerInvariant() && string.Equals(r.Data.name, entry.Data.name, StringComparison.OrdinalIgnoreCase));
      // Only the first tool with the name is migrated, later ones stay as the user's own tools.
      if (reg == null || !claimed.Add(reg.Data.id)) continue;
      BackupOnce(entry.File);
      entry.Data = new ToolData
      {
        id = reg.Data.id,
        name = entry.Data.name,
        enabled = entry.Data.enabled,
        index = entry.Data.index ?? "",
        tabIndex = entry.Data.tabIndex,
        rowBreak = entry.Data.rowBreak ?? "",
        categories = entry.Data.categories ?? "",
        materials = entry.Data.materials ?? "",
        SourceFile = entry.File,
      };
      dirty.Add(entry.File);
    }
  }

  private static void BackupOnce(string file)
  {
    var path = Path.Combine(Paths.ConfigPath, file);
    // Shared backup folder used by other mods. Not under the tools folder, which loads every file.
    var folder = Path.Combine(Paths.ConfigPath, "expand_world_backups");
    var backup = Path.Combine(folder, Path.GetFileName(file) + ".bak");
    if (!File.Exists(path) || File.Exists(backup)) return;
    Directory.CreateDirectory(folder);
    File.Copy(path, backup);
  }

  private static void AddMissing(HashSet<string> dirty)
  {
    foreach (var reg in Registry.Values.ToList())
    {
      var id = reg.Data.id;
      if (Raw.Any(e => string.Equals(e.Data.id, id, StringComparison.OrdinalIgnoreCase))) continue;
      // A copy without id is a detached tool the user wants to keep.
      if (Raw.Any(e => string.IsNullOrEmpty(e.Data.id) && e.Equipment.ToLowerInvariant() == reg.Equipment && string.Equals(e.Data.name, reg.Data.name, StringComparison.OrdinalIgnoreCase))) continue;
      var file = GetFile(reg.ModId);
      Raw.Add(new(file, reg.Equipment, new ToolData { id = id, name = reg.Data.name, SourceFile = file }));
      dirty.Add(file);
    }
  }

  private static void Sync()
  {
    var dirty = new HashSet<string>();
    Migrate(dirty);
    AddMissing(dirty);
    foreach (var file in dirty) Write(file);
    WriteSources();
    ToolSync.SetDefinitions(Raw.Where(e => e.Data.enabled && IsDefinition(e.Data)).Select(e => (e.Equipment.ToLowerInvariant(), e.Data)));

    var resolved = new Dictionary<string, List<ToolData>>();
    foreach (var entry in Raw)
    {
      if (!entry.Data.enabled) continue;
      var data = entry.Data;
      if (IsReference(data))
      {
        var source = GetSource(data.id);
        if (source == null) continue;
        data = Merge(data, source.Data);
      }
      var key = entry.Equipment.ToLowerInvariant();
      if (!resolved.TryGetValue(key, out var list))
        resolved[key] = list = [];
      list.Add(data);
    }
    Resolved = resolved;
    Tools = resolved.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Select(s => new Tool(s)).ToList());
    Log.Info($"Reloading {resolved.Values.SelectMany(x => x).Count()} tools.");
    ToolMenuPieces.Invalidate();
    RefreshMenu();
  }

  public static ToolData Import(string equipment, string tool)
  {
    var yaml = tool.Replace("\\n", "\n");
    var data = Yaml.Deserialize<ToolData>(yaml, "Import");
    Add(equipment, data);
    return data;
  }
  public static void Add(string equipment, ToolData tool)
  {
    var file = GetFile(DefaultModId);
    tool.SourceFile = file;
    Raw.Add(new(file, equipment, tool));
    Write(file);
    RequestSync();
  }
  public static string Export(string equipment, string name)
  {
    if (!TryGetToolData(equipment, name, out var tool))
    {
      if (!TryGetToolData(name, out tool, out equipment))
        return "";
    }
    // Exported tool is a standalone copy, not a reference.
    var copy = tool.Clone();
    copy.id = "";
    var yaml = Yaml.Serializer().Serialize(copy).Replace("\r\n", "\\n").Replace("\n", "\\n");
    return $"tool_import {equipment} {yaml}";
  }
  private static Dictionary<string, List<ToolData>> Resolved = [];
  public static Dictionary<string, List<Tool>> Tools = [];
  public static bool TryGetTool(string equipment, string name, out Tool tool)
  {
    tool = null!;
    if (Tools.TryGetValue(equipment, out var tools))
      tool = tools.FirstOrDefault(tool => string.Equals(tool.Name, name, StringComparison.OrdinalIgnoreCase));
    if (tool == null)
      tool = Tools.Values.SelectMany(tool => tool).FirstOrDefault(tool => string.Equals(tool.Name, name, StringComparison.OrdinalIgnoreCase));
    return tool != null;
  }
  public static bool TryGetToolData(string equipment, string name, out ToolData tool)
  {
    tool = null!;
    if (Resolved.TryGetValue(equipment.ToLowerInvariant(), out var tools))
    {
      tool = tools.FirstOrDefault(tool => string.Equals(tool.name, name, StringComparison.OrdinalIgnoreCase));
      return tool != null;
    }
    return tool != null;
  }
  public static bool TryGetToolData(string name, out ToolData tool, out string equipment)
  {
    tool = null!;
    equipment = "";
    foreach (var kvp in Resolved)
    {
      foreach (var toolData in kvp.Value)
      {
        if (string.Equals(toolData.name, name, StringComparison.OrdinalIgnoreCase))
        {
          tool = toolData;
          equipment = kvp.Key;
          return true;
        }
      }
    }
    return false;
  }
  public static List<Tool> Get(string equipment) => Tools.TryGetValue(equipment, out var tools) ? tools : [];
  public static List<Tool> GetAll() => [.. Tools.SelectMany(kvp => kvp.Value)];
  public static void FromFiles()
  {
    Raw.Clear();
    Yaml.LoadDictFromDirectory<List<ToolData>>(Paths.ConfigPath, Pattern, Folder, LoadTool);
    Sync();
  }

  private static void RefreshMenu()
  {
    Player.m_localPlayer?.UpdateAvailablePiecesList();
  }

  private static void LoadTool(string file, string equipment, List<ToolData> tools)
  {
    foreach (var tool in tools)
    {
      if (tool == null) continue;
      tool.SourceFile = file;
      Raw.Add(new(file, equipment, tool));
    }
  }

  public static void SetupWatcher()
  {
    Yaml.SetupWatcher(Paths.ConfigPath, Pattern, Folder, FromFiles);
  }

  public static List<string> GetReferencedIds() => [.. Raw.Where(e => IsReference(e.Data)).Select(e => e.Data.id).Distinct(StringComparer.OrdinalIgnoreCase)];
  public static int GetServerHash(string id) => ServerHashes.TryGetValue(id, out var hash) ? hash : 0;

  private static void SetServerTool(ServerTool tool)
  {
    var data = tool.Data.Clone();
    data.enabled = true;
    data.hash = tool.Hash;
    ServerRegistry[data.id] = new(ServerOrigin, tool.Equipment.ToLowerInvariant(), data);
    ServerHashes[data.id] = tool.Hash;
  }
  public static void UpdateServerTools(List<ServerTool> tools)
  {
    if (tools.Count == 0) return;
    foreach (var tool in tools) SetServerTool(tool);
    WriteSources();
    RequestSync();
  }

  public static string Enable(string id)
  {
    var server = ToolSync.Catalog != null && ToolSync.Catalog.TryGetValue(id, out var tool) ? tool : null;
    if (server != null)
    {
      SetServerTool(server);
      WriteSources();
    }
    var entries = Raw.Where(e => string.Equals(e.Data.id, id, StringComparison.OrdinalIgnoreCase)).ToList();
    if (entries.Count > 0)
    {
      foreach (var entry in entries) entry.Data.enabled = true;
      foreach (var file in entries.Select(e => e.File).Distinct()) Write(file);
      RequestSync();
      return $"Enabled tool {id}.";
    }
    var source = GetSource(id);
    if (source == null) return $"Tool {id} not found.";
    Add(source.Equipment, new ToolData { id = source.Data.id, name = source.Data.name });
    return $"Added tool {source.Data.name} to {source.Equipment}.";
  }

  public static string Disable(string id)
  {
    var entries = Raw.Where(e => string.Equals(e.Data.id, id, StringComparison.OrdinalIgnoreCase)).ToList();
    if (entries.Count == 0) return $"Tool {id} is not added.";
    // Mod tools would be added again, so they are only disabled.
    var keep = Registry.ContainsKey(id);
    foreach (var entry in entries)
    {
      if (keep || IsDefinition(entry.Data)) entry.Data.enabled = false;
      else Raw.Remove(entry);
    }
    if (!keep && ServerRegistry.Remove(id))
    {
      ServerHashes.Remove(id);
      WriteSources();
    }
    foreach (var file in entries.Select(e => e.File).Distinct()) Write(file);
    RequestSync();
    return $"Disabled tool {id}.";
  }

  public static List<ToolSource> GetSources()
  {
    Dictionary<string, ToolSource> sources = new(StringComparer.OrdinalIgnoreCase);
    foreach (var reg in Registry.Values)
      sources[reg.Data.id] = new(reg.Data.id, reg.ModId, reg.Equipment, GetSource(reg.Data.id)!.Data);
    foreach (var reg in ServerRegistry.Values)
      if (!sources.ContainsKey(reg.Data.id)) sources[reg.Data.id] = new(reg.Data.id, ServerOrigin, reg.Equipment, reg.Data);
    if (ToolSync.Catalog != null)
      foreach (var tool in ToolSync.Catalog.Values)
        if (!sources.ContainsKey(tool.Data.id)) sources[tool.Data.id] = new(tool.Data.id, ServerOrigin, tool.Equipment, tool.Data);
    foreach (var source in sources.Values)
      source.Enabled = Raw.Any(e => e.Data.enabled && string.Equals(e.Data.id, source.Id, StringComparison.OrdinalIgnoreCase));
    return [.. sources.Values];
  }

  // Same layout as the tool files so that tools can be copied as is.
  private static void LoadSources()
  {
    var path = Path.Combine(Paths.ConfigPath, ServerSourcesFile);
    if (!File.Exists(path)) return;
    var data = Yaml.Deserialize<Dictionary<string, List<ToolData>>>(File.ReadAllText(path), ServerSourcesFile);
    foreach (var kvp in data)
    {
      foreach (var tool in kvp.Value ?? [])
      {
        if (tool == null || string.IsNullOrEmpty(tool.id)) continue;
        ServerRegistry[tool.id] = new(ServerOrigin, kvp.Key.ToLowerInvariant(), tool);
        ServerHashes[tool.id] = tool.hash;
      }
    }
  }

  private static void WriteSources()
  {
    WriteSourceFile(SourcesFile, Registry.Values.OrderBy(r => r.Data.id));
    WriteSourceFile(ServerSourcesFile, ServerRegistry.Values.OrderBy(r => r.Data.id));
  }

  private static void WriteSourceFile(string file, IEnumerable<Registered> sources)
  {
    var data = new Dictionary<string, List<ToolData>>();
    foreach (var reg in sources)
    {
      if (!data.TryGetValue(reg.Equipment, out var list))
        data[reg.Equipment] = list = [];
      list.Add(reg.Data);
    }
    var path = Path.Combine(Paths.ConfigPath, file);
    var yaml = Yaml.Serializer().Serialize(data);
    if (File.Exists(path) && File.ReadAllText(path) == yaml) return;
    File.WriteAllText(path, yaml);
  }
}

public class ToolSource(string id, string origin, string equipment, ToolData data)
{
  public string Id = id;
  public string Origin = origin;
  public string Equipment = equipment;
  public ToolData Data = data;
  public bool Enabled;
}