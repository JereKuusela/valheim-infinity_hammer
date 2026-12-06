using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ServerDevcommands;

namespace InfinityHammer;

public class ServerTool(string equipment, ToolData data, int hash)
{
  public string Equipment = equipment;
  public ToolData Data = data;
  public int Hash = hash;
}

[HarmonyPatch]
public class ToolSync
{
  private const string RpcToolsRequest = "IH_ToolsRequest";
  private const string RpcTools = "IH_Tools";
  private const string RpcCatalogRequest = "IH_CatalogRequest";
  private const string RpcCatalog = "IH_Catalog";
  private const string RpcCatalogChanged = "IH_CatalogChanged";
  private const int MaxRequestedIds = 10000;

  // Server side.
  private static Dictionary<string, ServerTool> Definitions = new(StringComparer.OrdinalIgnoreCase);
  private static int DefinitionsHash;
  private static readonly List<ZRpc> Subscribers = [];

  // Client side, only kept in memory.
  public static Dictionary<string, ServerTool>? Catalog;
  private static int CatalogHash;
  private static readonly List<Action> CatalogCallbacks = [];

  private static ZRpc? ServerRpc => ZNet.instance && !ZNet.instance.IsServer() ? ZNet.instance.GetServerRPC() : null;

  [HarmonyPatch(typeof(ZNet), nameof(ZNet.OnNewConnection)), HarmonyPostfix]
  static void RegisterRpcs(ZNet __instance, ZNetPeer peer)
  {
    if (__instance.IsServer())
    {
      peer.m_rpc.Register<ZPackage>(RpcToolsRequest, RPC_ToolsRequest);
      peer.m_rpc.Register<int>(RpcCatalogRequest, RPC_CatalogRequest);
      return;
    }
    Catalog = null;
    CatalogHash = 0;
    CatalogCallbacks.Clear();
    peer.m_rpc.Register<ZPackage>(RpcTools, RPC_Tools);
    peer.m_rpc.Register<ZPackage>(RpcCatalog, RPC_Catalog);
    peer.m_rpc.Register<int>(RpcCatalogChanged, RPC_CatalogChanged);
  }

  // Server has registered its RPCs before sending the peer info.
  [HarmonyPatch(typeof(ZNet), nameof(ZNet.RPC_PeerInfo)), HarmonyPostfix]
  static void RequestOnConnect(ZNet __instance)
  {
    if (__instance.IsServer()) return;
    RequestTools();
  }

  public static void SetDefinitions(IEnumerable<(string equipment, ToolData data)> definitions)
  {
    Dictionary<string, ServerTool> tools = new(StringComparer.OrdinalIgnoreCase);
    foreach (var (equipment, data) in definitions)
      tools[data.id] = new(equipment, data, Yaml.Serializer().Serialize(data).GetStableHashCode());
    Definitions = tools;
    var hash = string.Join("|", tools.Values.OrderBy(t => t.Data.id, StringComparer.OrdinalIgnoreCase).Select(t => $"{t.Equipment}:{t.Hash}")).GetStableHashCode();
    if (hash == DefinitionsHash) return;
    DefinitionsHash = hash;
    NotifySubscribers();
  }

  private static void NotifySubscribers()
  {
    if (!ZNet.instance || !ZNet.instance.IsServer()) return;
    Subscribers.RemoveAll(rpc => ZNet.instance.GetPeer(rpc) == null);
    foreach (var rpc in Subscribers)
      rpc.Invoke(RpcCatalogChanged, DefinitionsHash);
  }

  public static void RequestTools()
  {
    var rpc = ServerRpc;
    if (rpc == null) return;
    var ids = ToolManager.GetReferencedIds();
    var pkg = new ZPackage();
    pkg.Write(ids.Count);
    foreach (var id in ids)
    {
      pkg.Write(id);
      pkg.Write(ToolManager.GetServerHash(id));
    }
    rpc.Invoke(RpcToolsRequest, pkg);
  }

  // Returns false when not connected to a server.
  public static bool RequestCatalog(Action? callback)
  {
    var rpc = ServerRpc;
    if (rpc == null) return false;
    if (callback != null) CatalogCallbacks.Add(callback);
    rpc.Invoke(RpcCatalogRequest, Catalog == null ? 0 : CatalogHash);
    return true;
  }

  private static void RPC_ToolsRequest(ZRpc rpc, ZPackage pkg)
  {
    if (!Subscribers.Contains(rpc)) Subscribers.Add(rpc);
    var count = pkg.ReadInt();
    if (count < 0 || count > MaxRequestedIds) return;
    List<ServerTool> changed = [];
    for (var i = 0; i < count; i++)
    {
      var id = pkg.ReadString();
      var hash = pkg.ReadInt();
      if (Definitions.TryGetValue(id, out var tool) && tool.Hash != hash) changed.Add(tool);
    }
    var response = new ZPackage();
    response.Write(DefinitionsHash);
    WriteTools(response, changed);
    rpc.Invoke(RpcTools, response);
  }

  private static void RPC_CatalogRequest(ZRpc rpc, int hash)
  {
    if (!Subscribers.Contains(rpc)) Subscribers.Add(rpc);
    var response = new ZPackage();
    response.Write(DefinitionsHash);
    var upToDate = hash != 0 && hash == DefinitionsHash;
    response.Write(upToDate);
    if (!upToDate) WriteTools(response, Definitions.Values);
    rpc.Invoke(RpcCatalog, response);
  }

  private static void RPC_Tools(ZRpc rpc, ZPackage pkg)
  {
    var hash = pkg.ReadInt();
    if (hash != CatalogHash) Catalog = null;
    ToolManager.UpdateServerTools(ReadTools(pkg));
  }

  private static void RPC_Catalog(ZRpc rpc, ZPackage pkg)
  {
    var hash = pkg.ReadInt();
    var upToDate = pkg.ReadBool();
    if (!upToDate)
    {
      Dictionary<string, ServerTool> catalog = new(StringComparer.OrdinalIgnoreCase);
      foreach (var tool in ReadTools(pkg)) catalog[tool.Data.id] = tool;
      Catalog = catalog;
      CatalogHash = hash;
    }
    var callbacks = CatalogCallbacks.ToList();
    CatalogCallbacks.Clear();
    foreach (var callback in callbacks) callback();
    if (HammerMenuCommand.CurrentMode == MenuMode.Sources) Player.m_localPlayer?.UpdateAvailablePiecesList();
  }

  private static void RPC_CatalogChanged(ZRpc rpc, int hash)
  {
    if (Catalog != null && hash == CatalogHash) return;
    Catalog = null;
    RequestTools();
    if (HammerMenuCommand.CurrentMode == MenuMode.Sources && Hud.IsPieceSelectionVisible()) RequestCatalog(null);
  }

  private static void WriteTools(ZPackage pkg, ICollection<ServerTool> tools)
  {
    var data = new ZPackage();
    data.Write(tools.Count);
    foreach (var tool in tools)
    {
      data.Write(tool.Equipment);
      data.Write(Yaml.Serializer().Serialize(tool.Data));
      data.Write(tool.Hash);
    }
    pkg.Write(Utils.Compress(data.GetArray()));
  }

  private static List<ServerTool> ReadTools(ZPackage pkg)
  {
    var data = new ZPackage(Utils.Decompress(pkg.ReadByteArray()));
    var count = data.ReadInt();
    List<ServerTool> tools = [];
    for (var i = 0; i < count; i++)
    {
      var equipment = data.ReadString();
      var yaml = data.ReadString();
      var hash = data.ReadInt();
      var tool = Yaml.Deserialize<ToolData>(yaml, "Server tools");
      if (tool == null || string.IsNullOrEmpty(tool.id) || string.IsNullOrEmpty(equipment)) continue;
      tools.Add(new(equipment, tool, hash));
    }
    return tools;
  }
}
