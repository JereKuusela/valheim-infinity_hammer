using BepInEx.Configuration;
using ServerDevcommands;
using Service;

namespace InfinityHammer;

public partial class Configuration
{

  public static bool IsEnabled(int hash, bool localValue) => Enabled && PermissionManager.Instance.IsFeatureEnabledByHash(InfinityPermissionHash.Section, hash, localValue);
#nullable disable
  public static ConfigEntry<bool> configNoResourceCost;
  public static bool NoResourceCost => IsEnabled(InfinityPermissionHash.NoResourceCost, configNoResourceCost.Value);
  public static ConfigEntry<bool> configNoDurabilityCost;
  public static bool NoDurabilityCost => IsEnabled(InfinityPermissionHash.NoDurabilityCost, configNoDurabilityCost.Value);
  public static ConfigEntry<bool> configNoStaminaCost;
  public static bool NoStaminaCost => IsEnabled(InfinityPermissionHash.NoStaminaCost, configNoStaminaCost.Value);
  public static ConfigEntry<bool> configGroupResourceCost;
  public static bool GroupResourceCost => IsEnabled(InfinityPermissionHash.GroupResourceCost, configGroupResourceCost.Value);
  public static ConfigEntry<bool> configIgnoreWards;
  public static bool IgnoreWards => IsEnabled(InfinityPermissionHash.IgnoreWards, configIgnoreWards.Value);
  public static ConfigEntry<bool> configIgnoreNoBuild;
  public static bool IgnoreNoBuild => IsEnabled(InfinityPermissionHash.IgnoreNoBuild, configIgnoreNoBuild.Value);
  public static ConfigEntry<bool> configAllowInDungeons;
  public static bool AllowInDungeons => IsEnabled(InfinityPermissionHash.AllowInDungeons, configAllowInDungeons.Value);
  public static ConfigEntry<bool> configIgnoreOtherRestrictions;
  public static bool IgnoreOtherRestrictions => IsEnabled(InfinityPermissionHash.IgnoreOtherRestrictions, configIgnoreOtherRestrictions.Value);
  public static ConfigEntry<bool> configPreferCorrectTools;
  public static bool PreferCorrectTools => configPreferCorrectTools.Value;
  public static ConfigEntry<bool> configRemoveAnything;
  public static bool RemoveAnything => IsEnabled(InfinityPermissionHash.RemoveAnything, configRemoveAnything.Value);
  public static ConfigEntry<bool> configDisableMessages;
  public static bool DisableMessages => configDisableMessages.Value;
  public static ConfigEntry<bool> configDisableSelectMessages;
  public static bool DisableSelectMessages => configDisableSelectMessages.Value;
  public static ConfigEntry<bool> configDisableOffsetMessages;
  public static bool DisableOffsetMessages => configDisableOffsetMessages.Value;
  public static ConfigEntry<bool> configDisableScaleMessages;
  public static bool DisableScaleMessages => configDisableScaleMessages.Value;
  public static ConfigEntry<bool> configDisableLoot;
  public static bool DisableLoot => IsEnabled(InfinityPermissionHash.DisableLoot, configDisableLoot.Value);
  public static ConfigEntry<bool> configRemoveContents;
  public static bool RemoveContents => configRemoveContents.Value;
  public static ConfigEntry<bool> configRepairAnything;
  public static bool RepairAnything => IsEnabled(InfinityPermissionHash.RepairAnything, configRepairAnything.Value);
  public static ConfigEntry<bool> configNoCreator;
  public static bool NoCreator => IsEnabled(InfinityPermissionHash.NoCreator, configNoCreator.Value);
  public static ConfigEntry<bool> configNoTarget;
  public static bool NoTarget => IsEnabled(InfinityPermissionHash.NoTarget, configNoTarget.Value);
  public static ConfigEntry<bool> configNoPhysics;
  public static bool NoPhysics => IsEnabled(InfinityPermissionHash.NoPhysics, configNoPhysics.Value);
  public static ConfigEntry<bool> configNoRemove;
  public static bool NoRemove => IsEnabled(InfinityPermissionHash.NoRemove, configNoRemove.Value);
  public static ConfigEntry<string> configZoopMagic;
  public static string ZoopMagic => configZoopMagic.Value;
  public static ConfigEntry<string> configZoopCurveAngle;
  public static float ZoopCurveAngle => Parse.Float(configZoopCurveAngle.Value);
  public static ConfigEntry<string> configZoopGap;
  public static float ZoopGap => Parse.Float(configZoopGap.Value);

  public static ConfigEntry<bool> configResetOffsetOnUnfreeze;
  public static bool ResetOffsetOnUnfreeze => configResetOffsetOnUnfreeze.Value;
  public static ConfigEntry<bool> configUnfreezeOnUnequip;
  public static bool UnfreezeOnUnequip => configUnfreezeOnUnequip.Value;
  public static ConfigEntry<bool> configUnfreezeOnSelect;
  public static bool UnfreezeOnSelect => configUnfreezeOnSelect.Value;
  public static ConfigEntry<string> configOverwriteHealth;
  public static float OverwriteHealth => IsEnabled(InfinityPermissionHash.OverwriteHealth, true) ? Parse.Float(configOverwriteHealth.Value) : 0f;
  public static ConfigEntry<string> configInvulnerability;
  public static string Invulnerability => IsEnabled(InfinityPermissionHash.Invulnerability, true) ? configInvulnerability.Value : InvulnerabilityMode.Off;
  public static ConfigEntry<string> configCenterPiece;
  public static string CenterPiece => configCenterPiece.Value;
  public static ConfigEntry<string> configSnapping;
  public static bool PreserveWear => configPreserveWear.Value;
  public static ConfigEntry<bool> configPreserveWear;
  public static string Snapping => configSnapping.Value;
  public static ConfigEntry<string> configRemoveArea;
  public static float RemoveArea => Enabled ? Parse.Float(configRemoveArea.Value) : 0f;
  public static ConfigEntry<string> configRange;
  public static float Range => IsEnabled(InfinityPermissionHash.Range, true) ? Parse.Float(configRange.Value) : 0f;
  public static ConfigEntry<bool> configPlaceEmptyRooms;
  public static bool PlaceEmptyRooms => configPlaceEmptyRooms.Value;
  public static ConfigEntry<bool> configScaleZSyncObjects;
  public static bool ScaleZSyncObjects => configScaleZSyncObjects.Value;
  public static ConfigEntry<string> configScalePrecision;
  public static float ScalePrecision => ParsePercentage(configScalePrecision.Value);
  public static ConfigWrapper Wrapper;

  private static float ParsePercentage(string value)
  {
    if (value.EndsWith("%", System.StringComparison.Ordinal))
      return Parse.Float(value.Substring(0, value.Length - 1), 5f) / 100f;
    return Parse.Float(value, 0.05f);
  }

#nullable enable

  public static void Init(ConfigWrapper wrapper)
  {
    Wrapper = wrapper;
    var section = "1. General";
    configRemoveArea = wrapper.Bind(section, "Remove area", "0", "Removes same objects within the radius.");
    configRange = wrapper.Bind(section, "Hammer range", "50", "Range for actions.");
    configNoResourceCost = wrapper.Bind(section, "No resource cost", false, "Removes resource costs.");
    configNoDurabilityCost = wrapper.Bind(section, "No durability cost", false, "Removes durability costs.");
    configNoStaminaCost = wrapper.Bind(section, "No stamina cost", false, "Removes stamina and eitr costs.");
    configGroupResourceCost = wrapper.Bind(section, "Group resource cost", false, "Requires resources (summed from all objects) when placing multiple objects or blueprints. Ignored when No resource cost is enabled.");
    configIgnoreWards = wrapper.Bind(section, "Ignore wards", true, "Ignores ward restrictions.");
    configIgnoreNoBuild = wrapper.Bind(section, "Ignore no build", true, "Ignores no build areas.");
    configAllowInDungeons = wrapper.Bind(section, "Allow in dungeons", true, "Allows building in dungeons.");
    configPreferCorrectTools = wrapper.Bind(section, "Prefer correct tools", true, "Commands equip the item that has the needed piece or tool. If disabled, the currently equipped hammer-like item is kept.");
    configRemoveAnything = wrapper.Bind(section, "Remove anything", false, "Allows removing anything.");
    configDisableLoot = wrapper.Bind(section, "Disable loot", false, "Prevents creatures and structures dropping loot when removed with the hammer.");
    configRemoveContents = wrapper.Bind(section, "Remove chest contents", false, "Removes anything also removes armor stand, item stand and chest contents.");
    configRepairAnything = wrapper.Bind(section, "Repair anything", false, "Allows reparing anything.");
    configOverwriteHealth = wrapper.Bind(section, "Overwrite health", "0", "Overwrites the health of built or repaired objects.");
    configInvulnerability = wrapper.Bind(section, "Set invulnerability", InvulnerabilityMode.Off, new ConfigDescription("Built objects are invulnerable.", new AcceptableValueList<string>(InvulnerabilityMode.Off, InvulnerabilityMode.On, InvulnerabilityMode.Damaged, InvulnerabilityMode.Worn, InvulnerabilityMode.Legacy)));
    configPreserveWear = wrapper.Bind(section, "Preserve wear levels", false, "Prevents wear level from being overridden by invulnerability");
    configZoopMagic = wrapper.Bind(section, "Zoop magic mode", ZoopMagicMode.Off, new ConfigDescription("Zoop magic mode.", new AcceptableValueList<string>(ZoopMagicMode.Off, ZoopMagicMode.Mild, ZoopMagicMode.Wild)));
    configZoopCurveAngle = wrapper.Bind(section, "Zoop curve angle", "22.5", "Degrees that each zoop turns in the curve zoop mode. For example 22.5 makes a circle of 16 pieces.");
    configZoopGap = wrapper.Bind(section, "Zoop gap", "0", "Meters between zooped objects. Negative value overlaps them.");
    configCenterPiece = wrapper.Bind(section, "Center piece mode", CenterPieceMode.Hover, new ConfigDescription("How the center object is picked when selecting multiple objects.", new AcceptableValueList<string>(CenterPieceMode.Hover, CenterPieceMode.Legacy)));

    configNoCreator = wrapper.Bind(section, "No creator", false, "Reduces save data by not setting the creator id.");
    configNoTarget = wrapper.Bind(section, "No target", false, "Prevents the build piece being targeted by enemies.");
    configNoPhysics = wrapper.Bind(section, "No physics", false, "Prevents objects from falling when placed.");
    configNoRemove = wrapper.Bind(section, "No remove", false, "Prevents the build piece from being removed by players.");
    configUnfreezeOnSelect = wrapper.Bind(section, "Unfreeze on select", true, "Removes the placement freeze when selecting a new object.");
    configResetOffsetOnUnfreeze = wrapper.Bind(section, "Reset offset on unfreeze", true, "Removes the placement offset when unfreezing the placement.");
    configUnfreezeOnUnequip = wrapper.Bind(section, "Unfreeze on unequip", true, "Removes the placement freeze when unequipping the hammer.");
    configSnapping = wrapper.Bind(section, "Snap points", SnappingMode.Corners, new ConfigDescription("Automatic snap points.", new AcceptableValueList<string>(SnappingMode.Off, SnappingMode.Edges, SnappingMode.Corners, SnappingMode.All)));
    configScaleZSyncObjects = wrapper.Bind(section, "Scale ZSyncTransform objects", false, "Allows scaling objects with ZSyncTransform (required Expand World Prefabs mod on server)");
    configScalePrecision = wrapper.Bind(section, "Scale precision", "5%", "Snaps hammer_zoom scaling changes to this percentage interval. Use 0 to disable.");
    configIgnoreOtherRestrictions = wrapper.Bind(section, "Ignore other restrictions", true, "Ignores any other restrictions (material, biome, etc.)");
    configPlaceEmptyRooms = wrapper.Bind(section, "Place empty rooms", false, "hammer_room command places rooms without their contents.");
    InitVisuals(wrapper);
    InitBinds(wrapper);
    section = "4. Messages";
    configDisableMessages = wrapper.Bind(section, "Disable messages", false, "Disables all messages from this mod.");
    configDisableOffsetMessages = wrapper.Bind(section, "Disable offset messages", false, "Disables messages from changing placement offset.");
    configDisableScaleMessages = wrapper.Bind(section, "Disable scale messages", false, "Disables messages from changing the scale.");
    configDisableSelectMessages = wrapper.Bind(section, "Disable select messages", false, "Disables messages from selecting objects.");

    InitOther(wrapper);
    InitTools(wrapper);
    InitBlueprint(wrapper);
    InitCustomMenu(wrapper);
  }

}

public static class InvulnerabilityMode
{
  public const string Off = "Off";
  public const string On = "On";
  public const string Damaged = "Damaged";
  public const string Worn = "Worn";
  public const string Legacy = "Legacy";
}
public static class SnappingMode
{
  public const string All = "All";
  public const string Corners = "Corners";
  public const string Edges = "Edges";
  public const string Off = "Off";
}
public static class CenterPieceMode
{
  public const string Hover = "Hover";
  public const string Legacy = "Legacy";
}
public static class ZoopMagicMode
{
  public const string Off = "Off";
  public const string Mild = "Mild";
  public const string Wild = "Wild";
}