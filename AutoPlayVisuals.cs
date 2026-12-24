using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SpunkStockToolBox;

internal static class AutoPlayVisuals
{
    private static readonly Dictionary<int, int> AttackHitFrames = new Dictionary<int, int>(4);
    private static readonly Dictionary<int, int> ConsumedFrames = new Dictionary<int, int>(16);

    internal static void NotifyHit(SimpleCharacterAttack attack)
    {
        if (attack != null)
        {
            AttackHitFrames[attack.GetInstanceID()] = Time.frameCount;
        }
    }

    internal static bool ConsumeHit(SimpleCharacterAttack attack, Component listener)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.TriggerVisuals.Value || attack == null || listener == null)
        {
            return false;
        }

        if (!AttackHitFrames.TryGetValue(attack.GetInstanceID(), out int hitFrame))
        {
            return false;
        }

        // Only react to hits from this frame or the previous frame (handles any Unity script execution order).
        int currentFrame = Time.frameCount;
        if (currentFrame - hitFrame > 1)
        {
            return false;
        }

        int listenerId = listener.GetInstanceID();
        if (ConsumedFrames.TryGetValue(listenerId, out int lastConsumed) && lastConsumed == hitFrame)
        {
            return false;
        }

        ConsumedFrames[listenerId] = hitFrame;
        return true;
    }

    internal static void ClearAll()
    {
        AttackHitFrames.Clear();
        ConsumedFrames.Clear();
    }
}

[HarmonyPatch(typeof(ClickToScale), "Update")]
internal static class AutoClickToScalePatch
{
    private static void Postfix(ClickToScale __instance, float ___baseScale)
    {
        BeatScroller scroller = BeatScroller.instance;
        if (scroller == null || !scroller.hasStarted || __instance.objectToScale == null)
        {
            return;
        }

        if (AutoPlayVisuals.ConsumeHit(__instance.theAttackScript, __instance))
        {
            float scaled = ___baseScale * __instance.scaleSize;
            __instance.objectToScale.localScale = new Vector3(scaled, scaled, __instance.transform.localScale.z);
        }
    }
}

[HarmonyPatch(typeof(ClickEnable), "Update")]
internal static class AutoClickEnablePatch
{
    private static void Postfix(ClickEnable __instance)
    {
        if (__instance.objectToEnable == null)
        {
            return;
        }

        if (AutoPlayVisuals.ConsumeHit(__instance.theAttackScript, __instance))
        {
            __instance.objectToEnable.SetActive(false);
            __instance.objectToEnable.SetActive(true);
        }
    }
}

[HarmonyPatch(typeof(PickShaderColor), "Update")]
internal static class AutoPickShaderColorPatch
{
    private static void Postfix(
        PickShaderColor __instance,
        bool ___sandbox,
        int ___stage,
        ref Color ___curGlow)
    {
        if (___sandbox || ___stage != 2)
        {
            return;
        }

        GameManager gm = GameManager.instance;
        if (gm == null || !AutoPlayVisuals.ConsumeHit(__instance.theAttackScript, __instance))
        {
            return;
        }

        if (gm.corruption >= 300f && gm.corruption < 600f)
        {
            ___curGlow = __instance.clickGlow;
        }
        else if (gm.corruption <= -300f && gm.corruption > -600f)
        {
            ___curGlow = __instance.PurificationGlow;
        }
    }
}
