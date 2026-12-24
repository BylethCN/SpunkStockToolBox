using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SpunkStockToolBox;

/// <summary>
/// Fixes two vanilla bugs in ModifierDisplay / GameManager:
/// 1. GameManager.TempoUp() calls modDisplay.DisplayMod("TempoUp!") with a trailing '!',
///    which fails to match the "TempoUp" prefab name in ModifierDisplay.modifiers, causing
///    modPrefab to keep the previous modifier's sprite (e.g. showing a duplicate Mini icon).
/// 2. ModifierDisplay.InitModifiers() forgets to add oneModRoll.redMod entries to modifiers.
/// </summary>
[HarmonyPatch(typeof(ModifierDisplay), "InitModifiers")]
internal static class ModifierDisplayInitPatch
{
    private static void Postfix(List<GameObject> ___modifiers)
    {
        if (!ToolBoxPlugin.FixModifierIcons.Value || ___modifiers == null)
        {
            return;
        }

        ModifierDisplayFixHelper.EnsureRedModsAdded(___modifiers);
    }
}

[HarmonyPatch(typeof(ModifierDisplay), "DisplayMod")]
internal static class ModifierDisplayFixPatch
{
    private static void Prefix(ref string modName, List<GameObject> ___modifiers)
    {
        if (!ToolBoxPlugin.FixModifierIcons.Value || string.IsNullOrEmpty(modName) || ___modifiers == null)
        {
            return;
        }

        ModifierDisplayFixHelper.EnsureRedModsAdded(___modifiers);

        // Fast path: exact match already exists.
        for (int i = 0; i < ___modifiers.Count; i++)
        {
            GameObject mod = ___modifiers[i];
            if (mod != null && mod.name == modName)
            {
                return;
            }
        }

        // Normalize mismatched names such as "TempoUp!" -> "TempoUp".
        string trimmed = modName.Trim().TrimEnd('!');
        for (int i = 0; i < ___modifiers.Count; i++)
        {
            GameObject mod = ___modifiers[i];
            if (mod != null && string.Equals(mod.name, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                modName = mod.name;
                return;
            }
        }
    }
}

internal static class ModifierDisplayFixHelper
{
    internal static void EnsureRedModsAdded(List<GameObject> modifiers)
    {
        GameManager gm = GameManager.instance;
        if (gm == null || gm.oneModRoll == null || gm.oneModRoll.redMod == null)
        {
            return;
        }

        List<GameObject> redMods = gm.oneModRoll.redMod;
        for (int i = 0; i < redMods.Count; i++)
        {
            GameObject redMod = redMods[i];
            if (redMod != null && !modifiers.Contains(redMod))
            {
                modifiers.Add(redMod);
            }
        }
    }
}
