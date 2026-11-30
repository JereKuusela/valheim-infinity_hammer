using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
namespace InfinityHammer;

[HarmonyPatch(typeof(BuildUi), nameof(BuildUi.ConfigureButtonNavigation))]
internal static class RowBreaks
{
  private static readonly List<GameObject> Spacers = [];

  private static void Prefix()
  {
    foreach (var spacer in Spacers)
    {
      if (!spacer) continue;
      spacer.SetActive(false);
      Object.Destroy(spacer);
    }
    Spacers.Clear();
  }

  private static void Postfix(BuildUi __instance)
  {
    if (!__instance.gameObject.activeInHierarchy || !string.IsNullOrEmpty(__instance.m_searchField.text)) return;
    if (__instance.m_pieceLists[__instance.m_currentPieceList].CanCustomizeTags) return;
    List<BuildUiPieceButton> buttons = [.. __instance.m_pieceButtons.Where(b => b && b.gameObject.activeSelf)];
    if (!buttons.Any(HasBreak)) return;
    var rows = AddSpacers(buttons, GetColumns(__instance.m_pieceButtonsContainer.GetComponent<GridLayoutGroup>()));
    if (Spacers.Count == 0) return;
    LayoutRebuilder.ForceRebuildLayoutImmediate(__instance.m_pieceScrollRect.content);
    ConfigureNavigation(rows, __instance.GetPieceListEdgeNavigation().selectOnLeft);
  }

  private static bool HasBreak(BuildUiPieceButton button) => button.Piece is BuildMenuTool { tool: { } tool } && (tool.BreakBefore || tool.BreakAfter);

  private static int GetColumns(GridLayoutGroup grid)
  {
    var width = ((RectTransform)grid.transform).rect.width - grid.padding.horizontal + grid.spacing.x + 0.001f;
    return Mathf.Max(1, Mathf.FloorToInt(width / (grid.cellSize.x + grid.spacing.x)));
  }

  private static List<List<BuildUiPieceButton>> AddSpacers(List<BuildUiPieceButton> buttons, int columns)
  {
    List<List<BuildUiPieceButton>> rows = [[]];
    var isBreak = false;
    foreach (var button in buttons)
    {
      var tool = button.Piece is BuildMenuTool menuTool ? menuTool.tool : null;
      var row = rows[rows.Count - 1];
      isBreak |= tool?.BreakBefore == true;
      if (row.Count == columns || (isBreak && row.Count > 0))
      {
        for (var i = row.Count; i < columns; i++) AddSpacer(button.transform);
        row = [];
        rows.Add(row);
      }
      row.Add(button);
      isBreak = tool?.BreakAfter == true;
    }
    return rows;
  }

  private static void AddSpacer(Transform button)
  {
    var spacer = new GameObject("IH_RowBreak", typeof(RectTransform));
    spacer.transform.SetParent(button.parent, false);
    spacer.transform.SetSiblingIndex(button.GetSiblingIndex());
    Spacers.Add(spacer);
  }

  private static void ConfigureNavigation(List<List<BuildUiPieceButton>> rows, Selectable edge)
  {
    for (var i = 0; i < rows.Count; i++)
    {
      for (var j = 0; j < rows[i].Count; j++)
      {
        var button = rows[i][j].GetComponent<Selectable>();
        var navigation = button.navigation;
        navigation.selectOnLeft = j > 0 ? Get(rows[i], j - 1) : edge;
        navigation.selectOnUp = i > 0 ? Get(rows[i - 1], j) : null;
        navigation.selectOnDown = i < rows.Count - 1 ? Get(rows[i + 1], j) : null;
        button.navigation = navigation;
      }
    }
  }

  private static Selectable Get(List<BuildUiPieceButton> row, int column) => row[Mathf.Min(column, row.Count - 1)].GetComponent<Selectable>();
}
