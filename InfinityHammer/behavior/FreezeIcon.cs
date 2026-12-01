using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
namespace InfinityHammer;

[HarmonyPatch]
public static class FreezeIcon
{
  private static StatusEffect? Effect;

  [HarmonyPatch(typeof(SEMan), nameof(SEMan.GetHUDStatusEffects)), HarmonyPostfix]
  static void AddFreezeIcon(SEMan __instance, List<StatusEffect> effects)
  {
    if (!Position.Override.HasValue || Configuration.HideFreezeIcon || !__instance.m_character.InPlaceMode()) return;
    if (!Effect)
    {
      Effect = ScriptableObject.CreateInstance<FreezeEffect>();
      Effect.m_name = "Freeze ON";
      Effect.m_icon = HammerHelper.FindSprite("Hammer");
    }
    effects.Add(Effect!);
  }
}

public class FreezeEffect : StatusEffect
{
  public override string GetTooltipString() => $"Placement position is frozen.\nUnfreeze key: {Configuration.freeze.Value}";
}
