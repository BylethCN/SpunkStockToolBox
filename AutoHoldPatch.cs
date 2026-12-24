using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SpunkStockToolBox;

[HarmonyPatch(typeof(NoteHold), "Update")]
internal static class AutoHoldPatch
{
    private const float VanillaReleaseThreshold = 0.7f;

    private static readonly HashSet<NoteHold> ActiveHolds = new HashSet<NoteHold>();
    private static readonly Dictionary<NoteHold, float> ActiveElapsed = new Dictionary<NoteHold, float>();
    private static readonly List<NoteHold> StaleBuffer = new List<NoteHold>();

    internal static int ActiveCount => ActiveHolds.Count;

    internal static void ClearHold(NoteHold instance)
    {
        if (instance == null)
        {
            return;
        }

        ActiveHolds.Remove(instance);
        ActiveElapsed.Remove(instance);
    }

    internal static void ClearAll()
    {
        ActiveHolds.Clear();
        ActiveElapsed.Clear();
    }

    internal static void UpdateAttackY(float newAttackY)
    {
        if (ActiveHolds.Count == 0)
        {
            return;
        }

        StaleBuffer.Clear();
        foreach (NoteHold hold in ActiveHolds)
        {
            if (hold == null)
            {
                StaleBuffer.Add(hold);
                continue;
            }

            if (hold.canBePressed)
            {
                hold.attackYPos = newAttackY;
            }
        }

        for (int i = 0; i < StaleBuffer.Count; i++)
        {
            ActiveHolds.Remove(StaleBuffer[i]);
            ActiveElapsed.Remove(StaleBuffer[i]);
        }
    }

    private static bool Prefix(
        NoteHold __instance,
        ref float ___spriteSize,
        GameObject ___theHub,
        SpriteRenderer ___theRenderer)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !__instance.canBePressed)
        {
            return true;
        }

        ActiveHolds.Add(__instance);

        BeatScroller scroller = BeatScroller.instance;
        if (scroller == null || !scroller.hasStarted || scroller.isPaused)
        {
            // While paused, freeze hold progress and prevent manual key-up misses.
            return false;
        }

        GameManager gm = GameManager.instance;
        if (gm == null || gm.hasWon || gm.progress >= gm.progressCap)
        {
            EndHold(__instance, ___theHub);
            return false;
        }

        if (___theRenderer == null)
        {
            return true;
        }

        if (ActiveElapsed.Count > 256)
        {
            ActiveElapsed.Clear();
        }

        ActiveElapsed.TryGetValue(__instance, out float elapsed);
        elapsed += Time.deltaTime;
        ActiveElapsed[__instance] = elapsed;

        float approachSign = RhythmMath.GetApproachSign(scroller, gm.MainHubPivot);
        float signedRemaining = (__instance.transform.position.y - __instance.attackYPos) * approachSign;

        bool timedOut = elapsed > ToolBoxPlugin.HoldTimeout.Value;
        bool reachedEnd = signedRemaining < VanillaReleaseThreshold;

        if (reachedEnd || timedOut)
        {
            ___spriteSize = 1f;
            ___theRenderer.size = new Vector2(___theRenderer.size.x, 1f);
            AwardHoldCompletion(__instance, gm);
            EndHold(__instance, ___theHub);
            return false;
        }

        ___spriteSize = signedRemaining;
        ___theRenderer.size = new Vector2(___theRenderer.size.x, signedRemaining);

        ParticleSystem particles = __instance.theParticles;
        if (particles != null)
        {
            particles.transform.localPosition = new Vector3(0f, -signedRemaining, 0f);
            if (!particles.isPlaying)
            {
                particles.Play();
            }
        }

        return false;
    }

    private static void AwardHoldCompletion(NoteHold instance, GameManager gm)
    {
        int customHits = ToolBoxPlugin.HoldBonusHits.Value;
        if (customHits > 0)
        {
            for (int i = 0; i < customHits; i++)
            {
                gm.PerfectHit();
            }
            return;
        }

        // Exact vanilla NoteHold scoring: awards PerfectHit per unit length of the hold bar.
        if (instance.releaseIndicator != null)
        {
            float releaseY = instance.releaseIndicator.transform.localPosition.y;
            for (int i = 0; i <= releaseY - 1f; i++)
            {
                gm.PerfectHit();
            }
        }
        else
        {
            gm.PerfectHit();
        }
    }

    private static void EndHold(NoteHold instance, GameObject hub)
    {
        ParticleSystem particles = instance.theParticles;
        if (particles != null && particles.isPlaying)
        {
            particles.Stop();
        }

        instance.canBePressed = false;
        ClearHold(instance);

        if (hub != null)
        {
            hub.SetActive(false);
            return;
        }

        Transform parent = instance.transform.parent;
        if (parent != null)
        {
            parent.gameObject.SetActive(false);
        }
        else
        {
            instance.gameObject.SetActive(false);
        }
    }
}

[HarmonyPatch(typeof(NoteHold), "OnEnable")]
internal static class AutoHoldOnEnablePatch
{
    private static void Postfix(NoteHold __instance)
    {
        AutoHoldPatch.ClearHold(__instance);
    }
}

[HarmonyPatch(typeof(NoteHold), "OnDisable")]
internal static class AutoHoldOnDisablePatch
{
    private static void Postfix(NoteHold __instance)
    {
        AutoHoldPatch.ClearHold(__instance);
    }
}

[HarmonyPatch(typeof(SimpleCharacterAttack), "GravitySwitch")]
internal static class AutoGravityPatch
{
    private static void Postfix(SimpleCharacterAttack __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value)
        {
            return;
        }

        AutoHoldPatch.UpdateAttackY(__instance.transform.position.y);
    }
}
