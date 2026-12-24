using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

/// <summary>
/// Automates the Samga2 post-round climax flow:
/// 1. Automatically clicks Samga2's "高潮" (InitCumButton) after a rhythm round finishes.
/// 2. During the 5-press X-Ray minigame, lets full pull-out -> thrust-in animation cycles play
///    between presses and clicks HitButton at peak depth (dPos >= 0.95) for guaranteed +10 every time.
/// 3. After damage is dealt, if bossHealth.health > 0 and RestartButton ("继续") appears,
///    automatically clicks it to enter the next round.
/// </summary>
[HarmonyPatch(typeof(Samga2MiniGame), "Update")]
internal static class AutoSamga2MiniGamePatch
{
    private const float MinPerfectDepth = 0.95f;
    private const float PeakDepth = 0.975f;
    private const float PullOutThreshold = 0.30f;
    private const int MinReadyFrames = 2;

    private static int _lastClickFrame = -1;

    // Climax (InitCumButton) auto-click tracking
    private static int _climaxTrackedId = -1;
    private static float _climaxReadySince = -1f;
    private static int _climaxReadyFrames;

    // Restart ("继续") auto-click tracking
    private static int _restartTrackedId = -1;
    private static float _restartReadySince = -1f;
    private static int _restartReadyFrames;
    private static bool _restartClickedThisCycle;

    // X-Ray thrust-cycle tracking per press
    private static int _miniGameId = -1;
    private static int _trackedPressCount = -1;
    private static bool _wasHitButtonActive;
    private static bool _sawPullOut;
    private static int _completedCycles;

    internal static void ResetState()
    {
        _lastClickFrame = -1;
        _climaxTrackedId = -1;
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;
        _restartTrackedId = -1;
        _restartReadySince = -1f;
        _restartReadyFrames = 0;
        _restartClickedThisCycle = false;
        ResetCycleState();
    }

    private static void ResetCycleState()
    {
        _miniGameId = -1;
        _trackedPressCount = -1;
        _wasHitButtonActive = false;
        _sawPullOut = false;
        _completedCycles = 0;
    }

    private static void Postfix(
        Samga2MiniGame __instance,
        float ___dPos,
        bool ___increasing,
        bool ___cumming,
        bool ___xRayActive,
        bool ___initAnimations)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoSamga2MiniGame.Value || __instance == null)
        {
            ResetState();
            return;
        }

        // 1. Auto-click Samga2's "继续" (RestartButton) after damage animation if boss still has health > 0.
        if (___initAnimations)
        {
            ResetCycleState();
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
            TryAutoClickRestart(__instance);
            return;
        }

        _restartReadySince = -1f;
        _restartReadyFrames = 0;
        _restartClickedThisCycle = false;

        // 2. Auto-click Samga2's "高潮" button (InitCumButton) when the rhythm round ends.
        if (!___xRayActive && !___cumming)
        {
            ResetCycleState();
            TryAutoClickClimax(__instance);
            return;
        }

        // Reset climax wait timer once X-Ray minigame has started.
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;

        // 2. X-Ray 5-press minigame with configurable pull-out / thrust-in animation cycles.
        if (___cumming || ___initAnimations || __instance.pressCount >= 5)
        {
            _wasHitButtonActive = false;
            _sawPullOut = false;
            _completedCycles = 0;
            return;
        }

        GameObject hitObj = __instance.HitButton;
        bool hitActive = hitObj != null && hitObj.activeInHierarchy;
        if (!hitActive)
        {
            _wasHitButtonActive = false;
            _sawPullOut = false;
            _completedCycles = 0;
            return;
        }

        int id = __instance.GetInstanceID();
        if (id != _miniGameId || __instance.pressCount != _trackedPressCount || !_wasHitButtonActive)
        {
            _miniGameId = id;
            _trackedPressCount = __instance.pressCount;
            _wasHitButtonActive = true;
            _sawPullOut = false;
            _completedCycles = 0;
            return;
        }

        if (Time.frameCount == _lastClickFrame)
        {
            return;
        }

        Button hitBtn = hitObj.GetComponent<Button>();
        if (hitBtn != null && (!hitBtn.enabled || !hitBtn.interactable))
        {
            return;
        }

        // Track full pull-out -> thrust-in cycles so we never click immediately while dPos is still stuck near 1.0 after a cum spurt.
        if (___dPos <= PullOutThreshold)
        {
            _sawPullOut = true;
            return;
        }

        if (!_sawPullOut)
        {
            return;
        }

        // Press 1 waits 1 thrust cycle so X-Ray shows a clean entrance; presses 2..5 wait the user-configured number of cycles.
        int configuredCycles = Mathf.Max(1, ToolBoxPlugin.Samga2ThrustCycles.Value);
        int requiredCycles = __instance.pressCount == 0 ? 1 : configuredCycles;

        // In Samga2MiniGame.HitPress(), score is Mathf.RoundToInt(dPos * 10f), so dPos >= 0.95 always yields +10.
        if (___dPos < MinPerfectDepth)
        {
            return;
        }

        // If we still have more animation cycles to watch, count this peak and wait for the next pull-out.
        if (_completedCycles + 1 < requiredCycles)
        {
            _completedCycles++;
            _sawPullOut = false;
            return;
        }

        // On the target cycle, trigger right at peak depth (increasing == false means rising toward 1.0; true means descending).
        bool atPeak = ___increasing || ___dPos >= PeakDepth;
        if (!atPeak)
        {
            BeatScroller scroller = BeatScroller.instance;
            if (scroller != null && scroller.crotchet > 0.001f)
            {
                float pitch = (scroller.theSong != null && scroller.theSong.pitch > 0.01f) ? scroller.theSong.pitch : 1f;
                float nextStep = (Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.2f) * pitch) / scroller.crotchet;
                if (___dPos + nextStep >= 1f)
                {
                    atPeak = true;
                }
            }
            else
            {
                atPeak = true;
            }
        }

        if (!atPeak)
        {
            return;
        }

        _lastClickFrame = Time.frameCount;
        _sawPullOut = false;
        _completedCycles = 0;

        int round = __instance.pressCount + 1;
        ToolBoxPlugin.Log?.LogInfo($"[AutoSamga2] 第 {round}/5 次深击自动触发 (dPos={___dPos:0.000}, +{Mathf.RoundToInt(___dPos * 10f)}, 抽插 {requiredCycles} 次)");

        if (hitBtn != null)
        {
            hitBtn.onClick.Invoke();
        }
        else
        {
            __instance.HitPress();
        }
    }

    private static void TryAutoClickClimax(Samga2MiniGame instance)
    {
        GameManager gm = GameManager.instance;
        if (gm == null || !gm.hasWon)
        {
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
            return;
        }

        GameObject cumObj = instance.InitCumButton;
        if (cumObj == null || !cumObj.activeInHierarchy)
        {
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
            return;
        }

        Button cumBtn = cumObj.GetComponent<Button>();
        if (cumBtn == null || !cumBtn.enabled || !cumBtn.interactable)
        {
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
            return;
        }

        if (Time.frameCount == _lastClickFrame)
        {
            return;
        }

        int id = instance.GetInstanceID();
        if (id != _climaxTrackedId || _climaxReadySince < 0f)
        {
            _climaxTrackedId = id;
            _climaxReadySince = Time.unscaledTime;
            _climaxReadyFrames = 1;
            return;
        }

        _climaxReadyFrames++;
        if (_climaxReadyFrames < MinReadyFrames)
        {
            return;
        }

        if (Time.unscaledTime - _climaxReadySince < ToolBoxPlugin.AutoEnduranceDelay.Value)
        {
            return;
        }

        _lastClickFrame = Time.frameCount;
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;

        ToolBoxPlugin.Log?.LogInfo("[AutoSamga2] 萨姆加 2 回合结束，自动点击「高潮」进入深击小游戏");
        cumBtn.onClick.Invoke();
    }

    private static void TryAutoClickRestart(Samga2MiniGame instance)
    {
        // If boss health reached 0, BossHealth.UpdateHealth() automatically transitions to the score screen.
        if (instance.bossHealth != null && instance.bossHealth.health <= 0)
        {
            _restartReadySince = -1f;
            _restartReadyFrames = 0;
            return;
        }

        GameObject restartObj = instance.RestartButton;
        if (restartObj == null || !restartObj.activeInHierarchy)
        {
            _restartReadySince = -1f;
            _restartReadyFrames = 0;
            _restartClickedThisCycle = false;
            return;
        }

        if (_restartClickedThisCycle || Time.frameCount == _lastClickFrame)
        {
            return;
        }

        Button restartBtn = restartObj.GetComponent<Button>();
        if (restartBtn == null || !restartBtn.enabled || !restartBtn.interactable)
        {
            _restartReadySince = -1f;
            _restartReadyFrames = 0;
            return;
        }

        int id = instance.GetInstanceID();
        if (id != _restartTrackedId || _restartReadySince < 0f)
        {
            _restartTrackedId = id;
            _restartReadySince = Time.unscaledTime;
            _restartReadyFrames = 1;
            return;
        }

        _restartReadyFrames++;
        if (_restartReadyFrames < MinReadyFrames)
        {
            return;
        }

        if (Time.unscaledTime - _restartReadySince < ToolBoxPlugin.AutoEnduranceDelay.Value)
        {
            return;
        }

        _lastClickFrame = Time.frameCount;
        _restartClickedThisCycle = true;
        _restartReadySince = -1f;
        _restartReadyFrames = 0;

        int remaining = instance.bossHealth != null ? instance.bossHealth.health : -1;
        ToolBoxPlugin.Log?.LogInfo($"[AutoSamga2] 萨姆加剩余耐力 {remaining}，自动点击「继续」进入下一轮");
        restartBtn.onClick.Invoke();
    }
}
