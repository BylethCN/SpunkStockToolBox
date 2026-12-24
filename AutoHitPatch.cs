using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpunkStockToolBox;

[HarmonyPatch(typeof(SimpleCharacterAttack), "Update")]
internal static class AutoHitPatch
{
    private const int NoteLayerMask = 1;
    private const int MaxHits = 64;

    private static readonly MethodInfo PogHitMethod = AccessTools.Method(typeof(SimpleCharacterAttack), "PogHit", new[] { typeof(RaycastHit2D) });
    private static readonly MethodInfo PogHoldMethod = AccessTools.Method(typeof(SimpleCharacterAttack), "PogHold", new[] { typeof(RaycastHit2D) });
    private static readonly MethodInfo GravitySwitchMethod = AccessTools.Method(typeof(SimpleCharacterAttack), "GravitySwitch", Type.EmptyTypes);

    private static readonly Action<SimpleCharacterAttack, RaycastHit2D> PogHitDelegate = CreateHitDelegate(PogHitMethod);
    private static readonly Action<SimpleCharacterAttack, RaycastHit2D> PogHoldDelegate = CreateHitDelegate(PogHoldMethod);
    private static readonly Action<SimpleCharacterAttack> GravitySwitchDelegate = CreateActionDelegate(GravitySwitchMethod);

    private static readonly RaycastHit2D[] Buffer = new RaycastHit2D[MaxHits];
    private static readonly object[] FallbackHitArgs = new object[1];

    private static Action<SimpleCharacterAttack, RaycastHit2D> CreateHitDelegate(MethodInfo method)
    {
        if (method == null)
        {
            return null;
        }

        try
        {
            return (Action<SimpleCharacterAttack, RaycastHit2D>)Delegate.CreateDelegate(
                typeof(Action<SimpleCharacterAttack, RaycastHit2D>),
                method);
        }
        catch (Exception ex)
        {
            ToolBoxPlugin.Log?.LogWarning($"[AutoPlay] 创建快速委托失败 ({method.Name})，将回退到反射调用: {ex.Message}");
            return null;
        }
    }

    private static Action<SimpleCharacterAttack> CreateActionDelegate(MethodInfo method)
    {
        if (method == null)
        {
            return null;
        }

        try
        {
            return (Action<SimpleCharacterAttack>)Delegate.CreateDelegate(
                typeof(Action<SimpleCharacterAttack>),
                method);
        }
        catch (Exception ex)
        {
            ToolBoxPlugin.Log?.LogWarning($"[AutoPlay] 创建快速委托失败 ({method.Name})，将回退到反射调用: {ex.Message}");
            return null;
        }
    }

    private static bool Prefix(SimpleCharacterAttack __instance, AudioSource ___diaPress, float ___spd)
    {
        Transform t = __instance.transform;

        // If the user is interacting with the F3 control panel while AutoPlay is OFF, block manual clicks from causing overclick misses.
        if (!ToolBoxPlugin.AutoEnabled.Value)
        {
            if (ToolBoxPlugin.Gui != null && ToolBoxPlugin.Gui.IsPointerOverUi())
            {
                if (t.localScale.y <= 1f)
                {
                    t.localScale = Vector2.Lerp(t.localScale, Vector2.one, ___spd * Time.deltaTime);
                }
                return false;
            }

            return true;
        }

        BeatScroller scroller = BeatScroller.instance;
        GameManager gm = GameManager.instance;

        if (scroller == null || !scroller.hasStarted || scroller.isPaused ||
            gm == null || gm.hasWon || gm.progress >= gm.progressCap)
        {
            return true;
        }

        float approachSign = RhythmMath.GetApproachSign(scroller, __instance.MainHubPivot);
        float scrollSpeed = RhythmMath.GetWorldScrollSpeed(scroller);

        // BeatScroller advances using AudioSettings.dspTime (real time), so unscaledDeltaTime matches note motion.
        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.25f);
        float frameStep = scrollSpeed * dt;

        // Positive TimingOffsetMs hits earlier; 0 hits on the mathematically closest frame to y == judgeY.
        float offsetUnits = (ToolBoxPlugin.TimingOffsetMs.Value / 1000f) * scrollSpeed;
        float triggerAhead = (frameStep * 0.5f) + offsetUnits;

        // Any note that has already crossed the judgement line (signedDist <= 0) is caught immediately
        // as long as it hasn't reached MissedNoteDetector yet, eliminating lag-spike & high-BPM misses.
        float absHitDist = Mathf.Abs(gm.hitDistance);
        float catchupLimit = -Mathf.Max(1.5f, absHitDist + frameStep * 1.5f);

        // Symmetric ray centered around the judgement line so both normal and flipped gravity work identically.
        float rayHalfSpan = Mathf.Clamp(Mathf.Max(2f, absHitDist + frameStep * 2f + Mathf.Abs(offsetUnits)), 2f, 10f);

        Vector2 center = new Vector2(t.position.x, t.position.y);
        Vector2 up = new Vector2(t.up.x, t.up.y);
        if (up.sqrMagnitude < 0.0001f)
        {
            up = Vector2.up;
        }
        else
        {
            up.Normalize();
        }

        Vector2 origin = center - up * rayHalfSpan;
        int hitCount = Physics2D.RaycastNonAlloc(origin, up, Buffer, rayHalfSpan * 2f, NoteLayerMask);

        bool hitAny = false;
        int pendingGravitySwitches = 0;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = Buffer[i];
            Collider2D col = hit.collider;
            if (col == null || !col.gameObject.activeInHierarchy)
            {
                continue;
            }

            string tag = col.tag;
            bool isHold = tag == "HoldNote";
            bool isGravity = !isHold && tag == "Gravity";
            bool isNammiCombo = !isHold && !isGravity && tag == "NammiCombo";

            if (!isHold && !isGravity && !isNammiCombo && tag != "Pog" && tag != "FissionClone")
            {
                continue;
            }

            // signedDist > 0: approaching; == 0: dead center; < 0: already passed judgement line.
            float signedDist = (col.transform.position.y - center.y) * approachSign;
            if (signedDist > triggerAhead || signedDist < catchupLimit)
            {
                continue;
            }

            if (isHold)
            {
                InvokeHit(__instance, PogHoldDelegate, PogHoldMethod, hit, gm);
            }
            else
            {
                InvokeHit(__instance, PogHitDelegate, PogHitMethod, hit, gm);
                if (isGravity)
                {
                    pendingGravitySwitches++;
                }
                else if (isNammiCombo && !gm.hypeComboStarted)
                {
                    gm.hypeComboStarted = true;
                }
            }

            hitAny = true;
        }

        if (hitAny)
        {
            if (ToolBoxPlugin.PlayHitSound.Value && ___diaPress != null)
            {
                ___diaPress.Play();
            }

            if (ToolBoxPlugin.TriggerVisuals.Value)
            {
                t.localScale = new Vector2(0.5f, 0.5f);
                AutoPlayVisuals.NotifyHit(__instance);
            }
        }

        // Defer GravitySwitch until after evaluating simultaneous notes so coordinates stay consistent mid-loop.
        for (int g = 0; g < pendingGravitySwitches; g++)
        {
            InvokeGravitySwitch(__instance);
        }

        if (!ToolBoxPlugin.BlockManualInput.Value && (ToolBoxPlugin.Gui == null || !ToolBoxPlugin.Gui.IsPointerOverUi()))
        {
            return true;
        }

        // Preserve vanilla receptor scale bounce-back while skipping manual key/mouse overclicks.
        if (t.localScale.y <= 1f)
        {
            t.localScale = Vector2.Lerp(t.localScale, Vector2.one, ___spd * Time.deltaTime);
        }

        return false;
    }

    private static void InvokeHit(
        SimpleCharacterAttack instance,
        Action<SimpleCharacterAttack, RaycastHit2D> fastDelegate,
        MethodInfo fallbackMethod,
        RaycastHit2D hit,
        GameManager gm)
    {
        if (fastDelegate == null && fallbackMethod == null)
        {
            return;
        }

        bool forcePerfect = ToolBoxPlugin.ForcePerfect.Value;
        float savedThreshold = gm.perfectThreshold;
        if (forcePerfect)
        {
            gm.perfectThreshold = 9999f;
        }

        try
        {
            if (fastDelegate != null)
            {
                fastDelegate(instance, hit);
            }
            else
            {
                FallbackHitArgs[0] = hit;
                fallbackMethod.Invoke(instance, FallbackHitArgs);
            }
        }
        catch (Exception ex)
        {
            ToolBoxPlugin.Log?.LogError($"[AutoPlay] 判定调用失败: {ex}");
        }
        finally
        {
            if (forcePerfect)
            {
                gm.perfectThreshold = savedThreshold;
            }
        }
    }

    private static void InvokeGravitySwitch(SimpleCharacterAttack instance)
    {
        try
        {
            if (GravitySwitchDelegate != null)
            {
                GravitySwitchDelegate(instance);
            }
            else
            {
                GravitySwitchMethod?.Invoke(instance, null);
            }
        }
        catch (Exception ex)
        {
            ToolBoxPlugin.Log?.LogError($"[AutoPlay] 重力翻转调用失败: {ex}");
        }
    }
}
