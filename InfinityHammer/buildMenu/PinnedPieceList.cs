using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
namespace InfinityHammer;

// Native lists follow the available set order, so tools are moved to their configured slots.
// Infinity Hammer pages are already ordered by HammerPieceList.
internal sealed class PinnedPieceList(IPieceList original, bool reorder) : IPieceList
{
  private readonly ByMaterialPieceList? materials = original as ByMaterialPieceList;
  // Tool categories/materials that no piece uses, shown before the native tags.
  private readonly List<(int id, string name, string display)> extraTags = [];
  private readonly List<int> tagOrder = [];
  public int ShowAllIndex { get; private set; }
  public string DisplayName => original.DisplayName;
  public bool ShowTags => original.ShowTags;
  public bool CanCustomizeTags => original.CanCustomizeTags;
  public int TagCount => extraTags.Count + original.TagCount;
  public int TagSeparatorIndex => original.TagSeparatorIndex < 0 ? -1 : original.TagSeparatorIndex + extraTags.Count;
  public string GetTagDisplayName(int index)
  {
    index = ToUnsorted(index);
    return index < extraTags.Count ? extraTags[index].display : original.GetTagDisplayName(index - extraTags.Count);
  }
  public int GetTagIdByIndex(int index)
  {
    index = ToUnsorted(index);
    return index < extraTags.Count ? extraTags[index].id : original.GetTagIdByIndex(index - extraTags.Count);
  }
  private int ToUnsorted(int index) => index < tagOrder.Count ? tagOrder[index] : index;
  public void UpdateAvailableTags(PieceTable buildTool)
  {
    original.UpdateAvailableTags(buildTool);
    extraTags.Clear();
    tagOrder.Clear();
    ShowAllIndex = 0;
    if (Hammer.IsInfinityHammer(buildTool) || !reorder) return;
    HashSet<int> existing = [.. Enumerable.Range(0, original.TagCount).Select(original.GetTagIdByIndex)];
    foreach (var piece in buildTool.m_availablePieces)
    {
      if (piece is not BuildMenuTool { tool: { } tool }) continue;
      var names = materials != null ? tool.Materials : tool.Categories;
      if (names == null) continue;
      foreach (var name in names)
      {
        var (key, display) = materials != null ? ResolveMaterial(name) : (name.ToLowerInvariant(), name);
        var id = key.GetStableHashCode();
        if (existing.Add(id)) extraTags.Add((id, key, display));
      }
    }
    if (original is HammerPieceList) SortTags();
  }
  private void SortTags()
  {
    if (Configuration.PrioritizedCategories.Length == 0) return;
    List<string> names = [.. extraTags.Select(extra => extra.name), .. Enumerable.Range(0, original.TagCount).Select(GetTagName)];
    foreach (var category in Configuration.PrioritizedCategories)
    {
      if (category == "all") ShowAllIndex = tagOrder.Count;
      var index = names.IndexOf(category);
      if (index >= 0 && !tagOrder.Contains(index)) tagOrder.Add(index);
    }
    tagOrder.AddRange(Enumerable.Range(0, names.Count).Except(tagOrder).ToList());
  }
  private string GetTagName(int index)
  {
    var usages = System.Enum.GetNames(typeof(Piece.UsageTagFlags));
    var id = original.GetTagIdByIndex(index);
    var name = id >= 0 && id < usages.Length ? usages[id] : Localization.instance.Localize(original.GetTagDisplayName(index));
    return name.ToLowerInvariant();
  }
  private static (string name, string display) ResolveMaterial(string name)
  {
    var item = ObjectDB.instance ? ObjectDB.instance.m_items.FirstOrDefault(i => i && i.name.Equals(name, System.StringComparison.OrdinalIgnoreCase)) : null;
    if (item && item!.TryGetComponent<ItemDrop>(out var drop)) return (item.name, drop.m_itemData.m_shared.m_name);
    return (name, name);
  }
  private string? GetExtraTag(int tag)
  {
    foreach (var extra in extraTags)
      if (extra.id == tag) return extra.name;
    return null;
  }
  public void GetAvailablePiecesWithTag(int tag, PieceTable buildTool, IList<Piece> pieces)
  {
    if (reorder) Fill(tag, buildTool, pieces);
    else original.GetAvailablePiecesWithTag(tag, buildTool, pieces);
    CustomMenu.EnsureIcons(pieces);
  }
  private void Fill(int tag, PieceTable buildTool, IList<Piece> pieces)
  {
    var extra = GetExtraTag(tag);
    // Native lists would fail to resolve the unknown tag.
    if (extra == null)
      original.GetAvailablePiecesWithTag(tag, buildTool, pieces);
    else
    {
      foreach (var piece in buildTool.m_availablePieces)
        if (piece.m_repairPiece || piece.m_removePiece) pieces.Add(piece);
    }
    if (Hammer.IsInfinityHammer(buildTool)) return;
    var equipment = CustomMenu.PieceTableToEquipment(buildTool);
    var tools = ToolManager.Get(equipment);
    MoveMenuButtons(tools, buildTool, pieces);
    if (tools.Count == 0) return;
    if (tag != -1) AddTaggedTools(tag, extra, buildTool, pieces);
    List<(int index, BuildMenuTool piece)> pinned = [];
    for (var i = pieces.Count - 1; i >= 0; i--)
    {
      if (pieces[i] is not BuildMenuTool button || button.tool == null) continue;
      var index = tools.IndexOf(button.tool);
      if (index < 0) continue;
      pieces.RemoveAt(i);
      if (tag == -1 && !button.tool.ShowInAll) continue;
      pinned.Add((index, button));
    }
    if (pinned.Count == 0) return;
    pinned.Sort((a, b) => a.index.CompareTo(b.index));
    // Same slot logic as AddTools: explicit index, otherwise right after the previous tool.
    var previous = equipment == "hammer" ? 0 : pieces.Count - 1;
    foreach (var (_, piece) in pinned)
    {
      var slot = piece.tool!.GetSlot(pieces, previous);
      if (slot < 0) continue;
      pieces.Insert(slot, piece);
      previous = slot;
    }
  }
  // Navigation buttons (like back when browsing other build tools) are first in every tag.
  private static void MoveMenuButtons(List<Tool> tools, PieceTable buildTool, IList<Piece> pieces)
  {
    for (var i = pieces.Count - 1; i >= 0; i--)
    {
      if (pieces[i] is BuildMenuTool { tool: { } tool } && !tools.Contains(tool))
        pieces.RemoveAt(i);
    }
    foreach (var piece in buildTool.m_availablePieces)
    {
      if (piece is BuildMenuTool { tool: { } tool } && !tools.Contains(tool))
        pieces.Insert(0, piece);
    }
  }
  // Native filters never match tools. Without own tags, tools placed next to a piece follow it (hidden later if missing).
  private void AddTaggedTools(int tag, string? extra, PieceTable buildTool, IList<Piece> pieces)
  {
    var material = extra;
    if (material == null && materials != null)
    {
      var requirement = materials.GetTagById(tag);
      if (requirement != null && requirement.m_resItem) material = requirement.m_resItem.gameObject.name;
    }
    foreach (var piece in buildTool.m_availablePieces)
    {
      if (piece is not BuildMenuTool { tool: { } tool } || pieces.Contains(piece)) continue;
      bool add;
      if (materials != null)
        add = tool.Materials == null ? tool.FollowsPiece : material != null && tool.Materials.Contains(material);
      else if (extra != null)
        add = tool.Categories?.Contains(extra) == true;
      else
        add = tool.Usage == 0 && tool.Categories == null && tool.FollowsPiece;
      if (add) pieces.Add(piece);
    }
  }
}

[HarmonyPatch(typeof(BuildUi), nameof(BuildUi.PlaceSeparator))]
internal static class ShowAllPosition
{
  private static void Prefix(BuildUi __instance)
  {
    if (__instance.m_pieceLists[__instance.m_currentPieceList] is not PinnedPieceList list) return;
    var showAll = __instance.m_showAllTagsButton.transform;
    showAll.SetAsFirstSibling();
    if (list.ShowAllIndex > 0)
      showAll.SetSiblingIndex(__instance.m_tagButtons[list.ShowAllIndex - 1].transform.GetSiblingIndex());
  }
}

[HarmonyPatch(typeof(BuildUi), nameof(BuildUi.UpdateTagButtons))]
internal static class FirstTagSelection
{
  private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
  {
    return new CodeMatcher(instructions)
      .MatchForward(false, new CodeMatch(OpCodes.Ldc_I4_M1))
      .SetAndAdvance(OpCodes.Ldarg_0, null)
      .InsertAndAdvance(new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FirstTagSelection), nameof(GetFirstTag))))
      .InstructionEnumeration();
  }
  private static int GetFirstTag(BuildUi ui) =>
    ui.m_pieceLists[ui.m_currentPieceList] is PinnedPieceList { ShowAllIndex: > 0 } && ui.m_tagButtons.Count > 0 ? ui.m_tagButtons[0].m_tagId : -1;
}

[HarmonyPatch(typeof(BuildUi), nameof(BuildUi.UpdateSearch))]
internal static class SearchToolVisibility
{
  private static void Postfix(BuildUi __instance)
  {
    var table = Player.m_localPlayer ? Player.m_localPlayer.m_buildPieces : null;
    if (!table) return;
    var pipettes = ToolManager.Get("hammer");
    var changed = false;
    foreach (var button in __instance.m_pieceButtons)
    {
      if (!button || button.Piece is not BuildMenuTool { tool: { } tool }) continue;
      var visible = button.gameObject.activeSelf;
      if (pipettes.Contains(tool) && table.m_availablePieces.Contains(button.Piece)) visible = true;
      if (tool.FollowsPiece && !IsTargetVisible(__instance, tool)) visible = false;
      if (visible == button.gameObject.activeSelf) continue;
      button.gameObject.SetActive(visible);
      changed = true;
    }
    if (changed) __instance.ConfigureButtonNavigation();
  }
  private static bool IsTargetVisible(BuildUi ui, Tool tool)
  {
    foreach (var button in ui.m_pieceButtons)
    {
      if (button && button.Piece && Tool.IsNamed(button.Piece, tool.TargetPiece))
        return button.gameObject.activeSelf;
    }
    return false;
  }
}
