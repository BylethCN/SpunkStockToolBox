using HarmonyLib;
using UnityEngine;

namespace SpunkStockToolBox;

internal static class GoldStore
{
    internal const string SaveKey = "GoldRep";

    internal static bool TryOverride(string key, out int value)
    {
        value = 0;
        if (!ToolBoxPlugin.GoldEnabled.Value || key != SaveKey)
        {
            return false;
        }

        value = ToolBoxPlugin.GoldAmount.Value;
        return true;
    }
}

[HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.GetInt), new[] { typeof(string) })]
internal static class GoldGetIntPatch
{
    private static bool Prefix(string key, ref int __result)
    {
        if (!GoldStore.TryOverride(key, out int value))
        {
            return true;
        }

        __result = value;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.GetInt), new[] { typeof(string), typeof(int) })]
internal static class GoldGetIntWithDefaultPatch
{
    private static bool Prefix(string key, ref int __result)
    {
        if (!GoldStore.TryOverride(key, out int value))
        {
            return true;
        }

        __result = value;
        return false;
    }
}

[HarmonyPatch(typeof(PlayerPrefs), nameof(PlayerPrefs.SetInt))]
internal static class GoldSetIntPatch
{
    private static void Prefix(string key, ref int value)
    {
        if (GoldStore.TryOverride(key, out int overrideValue))
        {
            value = overrideValue;
        }
    }
}
