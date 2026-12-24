using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

/// <summary>
/// Automates the Yu &amp; Mei duo stage (level68 / level89 Gauntlet):
/// 1. Tracks the active YuMeiManager (so AutoCardSelectPatch prioritizes "Blessing").
/// 2. When on Yu without a Blessing charge (corruption &lt; 1), swaps to Mei right before
///    Yu's progress bar reaches an active negative modifier (Hex / Conjure / Bewitch).
/// 3. While on Mei, prevents Yu's decaying bar from hitting 0 (anti-GameOver rescue) and
///    swaps back to Yu once Blessing charge(s) are acquired (and no Blessing icons remain
///    uncollected on Mei's bar).
/// 4. Automates Mei's unlimited climax ("高潮！") -&gt; "再次！" loop, while stopping cleanly
///    when Yu finishes (FinishButton / final ending stays manual).
/// </summary>
[HarmonyPatch(typeof(YuMeiManager))]
internal static class AutoYuMeiPatch
{
    private const int MinReadyFrames = 2;
    private const float ModRefreshInterval = 0.25f;
    private const float ScanInterval = 0.05f;
    private const float ReturnSwapCooldown = 0.35f;

    private static YuMeiManager _activeManager;
    private static bool _searchedThisScene;
    private static bool _isYuActive = true;

    private static readonly List<DoubleMod> CachedNegativeMods = new List<DoubleMod>(8);
    private static readonly List<DoubleMod> CachedBlessingMods = new List<DoubleMod>(8);
    private static readonly Vector3[] WorldCorners = new Vector3[4];
    private static float _nextModRefreshTime;

    private static int _lastSwapFrame = -1;
    private static float _nextReturnSwapTime;

    private static float _nextBtnScanTime;
    private static float _climaxReadySince = -1f;
    private static int _climaxReadyFrames;
    private static bool _climaxClickedThisWin;
    private static float _againReadySince = -1f;
    private static int _againReadyFrames;
    private static int _lastAgainClickFrame = -1;

    internal static bool IsYuMeiSceneActive
    {
        get
        {
            if (_activeManager == null && !_searchedThisScene)
            {
                _searchedThisScene = true;
                _activeManager = UnityEngine.Object.FindObjectOfType<YuMeiManager>();
            }

            return _activeManager != null;
        }
    }

    internal static void ResetState()
    {
        _activeManager = null;
        _searchedThisScene = false;
        _isYuActive = true;
        CachedNegativeMods.Clear();
        CachedBlessingMods.Clear();
        _nextModRefreshTime = 0f;
        _lastSwapFrame = -1;
        _nextReturnSwapTime = 0f;
        _nextBtnScanTime = 0f;
        ResetRoundButtons();
        _climaxClickedThisWin = false;
        _lastAgainClickFrame = -1;
    }

    [HarmonyPostfix]
    [HarmonyPatch("Awake")]
    private static void AwakePostfix(YuMeiManager __instance)
    {
        _activeManager = __instance;
        _searchedThisScene = true;
        _isYuActive = true;
        CachedNegativeMods.Clear();
        CachedBlessingMods.Clear();
        _nextModRefreshTime = 0f;
    }

    [HarmonyPostfix]
    [HarmonyPatch("Update")]
    private static void UpdatePostfix(YuMeiManager __instance, bool ___isYu)
    {
        _activeManager = __instance;
        _searchedThisScene = true;
        _isYuActive = ___isYu;

        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoYuMei.Value || __instance == null)
        {
            ResetRoundButtons();
            return;
        }

        GameManager gm = GameManager.instance;
        BeatScroller scroller = BeatScroller.instance;
        if (gm == null || scroller == null)
        {
            ResetRoundButtons();
            return;
        }

        if (!gm.hasWon)
        {
            _climaxClickedThisWin = false;
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
        }

        if (!scroller.hasStarted)
        {
            _nextModRefreshTime = 0f;
        }

        // Active song phase: handle automatic swapping between Yu and Mei.
        if (!scroller.isPaused && !gm.hasWon && scroller.hasStarted)
        {
            _againReadySince = -1f;
            _againReadyFrames = 0;
            TickAutoSwap(__instance, gm, ___isYu);
            return;
        }

        // Yu reached 100%: ForceEndScreen() shows FinishButton -> stop cleanly for manual ending.
        if (___isYu)
        {
            ResetRoundButtons();
            return;
        }

        // Mei reached 100%: automate Mei's "高潮！" -> "再次！" loop to farm more Blessings.
        if (gm.hasWon && TryAutoClickMeiClimax(gm))
        {
            return;
        }

        if (!gm.introPlaying && (__instance.FinishButton == null || !__instance.FinishButton.gameObject.activeInHierarchy))
        {
            TryAutoClickMeiAgain(__instance);
        }
        else
        {
            _againReadySince = -1f;
            _againReadyFrames = 0;
        }
    }

    private static void TickAutoSwap(YuMeiManager mgr, GameManager gm, bool isYu)
    {
        if (Time.frameCount == _lastSwapFrame)
        {
            return;
        }

        RefreshModCachesIfNeeded();

        float blessings = gm.corruption;
        int remainingNegatives = CountActiveMods(CachedNegativeMods);
        int pendingBlessingsOnMei = CountActiveMods(CachedBlessingMods);

        float yuDangerFloor = Mathf.Clamp(Mathf.Max(0.16f, gm.decreaseSpd * 3.5f), 0.14f, 0.24f);

        if (isYu)
        {
            // Only dodge when we have no Blessing shield to resist the upcoming negative modifier.
            if (blessings < 1f && remainingNegatives > 0 && mgr.yuProgress > 0.12f)
            {
                if (IsApproachingNegativeModifier(mgr, gm, out string upcomingTag))
                {
                    // Avoid trapping in a 0-progress swap loop if a modifier somehow sits below danger floor.
                    if (mgr.yuProgress > yuDangerFloor + 0.03f || mgr.yuProgress > 0.20f)
                    {
                        _lastSwapFrame = Time.frameCount;
                        _nextReturnSwapTime = Time.unscaledTime + ReturnSwapCooldown;
                        ToolBoxPlugin.Log?.LogInfo(
                            $"[AutoYuMei] 余进度 ({mgr.yuProgress:0.00}) 即将触碰负面道具「{upcomingTag}」且无祝福，自动切换至阿美");
                        mgr.SwapGirl();
                    }
                }
            }

            return;
        }

        // Currently on Mei (isYu == false):
        // 1. Emergency rescue: Yu's bar drains while on Mei; swap back before Yu can hit 0 and GameOver.
        if (mgr.yuProgress <= yuDangerFloor && mgr.meiProgress < 0.94f)
        {
            _lastSwapFrame = Time.frameCount;
            _nextReturnSwapTime = Time.unscaledTime + ReturnSwapCooldown;
            ToolBoxPlugin.Log?.LogInfo(
                $"[AutoYuMei] 余进度降至安全线 ({mgr.yuProgress:0.00})，自动切回余防止失败");
            mgr.SwapGirl();
            return;
        }

        if (Time.unscaledTime < _nextReturnSwapTime)
        {
            return;
        }

        // 2. All negative modifiers on Yu are already cleared -> return to Yu to finish the stage.
        if (remainingNegatives == 0 && mgr.meiProgress < 0.90f)
        {
            _lastSwapFrame = Time.frameCount;
            _nextReturnSwapTime = Time.unscaledTime + ReturnSwapCooldown;
            ToolBoxPlugin.Log?.LogInfo("[AutoYuMei] 余进度条负面道具已全部清除，自动切回余冲刺通关");
            mgr.SwapGirl();
            return;
        }

        // 3. We now have Blessing shield(s) and no uncollected Blessing icons remain on Mei's bar -> return to Yu.
        if (blessings >= 1f && pendingBlessingsOnMei == 0 && mgr.meiProgress < 0.85f)
        {
            _lastSwapFrame = Time.frameCount;
            _nextReturnSwapTime = Time.unscaledTime + ReturnSwapCooldown;
            ToolBoxPlugin.Log?.LogInfo(
                $"[AutoYuMei] 已获取「祝福」(x{Mathf.FloorToInt(blessings)})，自动切回余抵消负面道具");
            mgr.SwapGirl();
        }
    }

    private static bool IsApproachingNegativeModifier(YuMeiManager mgr, GameManager gm, out string modTag)
    {
        modTag = null;
        Slider yuBar = mgr.YuProgressBar;
        if (yuBar == null)
        {
            return false;
        }

        if (!TryGetHandleBoundsY(yuBar, out float handleMinY, out float handleMaxY))
        {
            return false;
        }

        RectTransform barRect = yuBar.GetComponent<RectTransform>();
        if (barRect == null)
        {
            return false;
        }

        barRect.GetWorldCorners(WorldCorners);
        float barWorldHeight = Mathf.Abs(WorldCorners[1].y - WorldCorners[0].y);
        if (barWorldHeight <= 0.0001f)
        {
            return false;
        }

        float valueSpan = Mathf.Max(0.01f, yuBar.maxValue - yuBar.minValue);
        // Look ahead ~3.5 Perfect hits (covers CritHit 2x~3x + Double/Fission simultaneous notes) before collision.
        float lookaheadProgress = Mathf.Clamp(Mathf.Max(0.09f, gm.perfectIncrease * 3.5f), 0.09f, 0.20f);
        float lookaheadWorldY = (lookaheadProgress / valueSpan) * barWorldHeight;

        float closestGap = float.PositiveInfinity;
        for (int i = 0; i < CachedNegativeMods.Count; i++)
        {
            DoubleMod mod = CachedNegativeMods[i];
            if (mod == null || !mod.gameObject.activeInHierarchy)
            {
                continue;
            }

            float modMinY;
            float modCenterY;
            Collider2D col = mod.GetComponent<Collider2D>();
            if (col != null && col.enabled)
            {
                Bounds b = col.bounds;
                modMinY = b.min.y;
                modCenterY = b.center.y;
            }
            else
            {
                modMinY = mod.transform.position.y;
                modCenterY = modMinY;
            }

            // Ignore modifiers already behind the handle.
            if (modCenterY <= handleMinY)
            {
                continue;
            }

            float gap = modMinY - handleMaxY;
            if (gap <= lookaheadWorldY && gap < closestGap)
            {
                closestGap = gap;
                modTag = mod.gameObject.tag;
            }
        }

        return modTag != null;
    }

    private static bool TryGetHandleBoundsY(Slider bar, out float minY, out float maxY)
    {
        if (bar.handleRect != null)
        {
            Collider2D col = bar.handleRect.GetComponentInChildren<Collider2D>();
            if (col != null && col.enabled)
            {
                Bounds b = col.bounds;
                minY = b.min.y;
                maxY = b.max.y;
                return true;
            }

            float y = bar.handleRect.position.y;
            minY = y;
            maxY = y;
            return true;
        }

        if (bar.fillRect != null)
        {
            bar.fillRect.GetWorldCorners(WorldCorners);
            minY = WorldCorners[0].y;
            maxY = WorldCorners[1].y;
            return true;
        }

        minY = 0f;
        maxY = 0f;
        return false;
    }

    private static void RefreshModCachesIfNeeded()
    {
        if (Time.unscaledTime < _nextModRefreshTime && (CachedNegativeMods.Count > 0 || CachedBlessingMods.Count > 0))
        {
            return;
        }

        _nextModRefreshTime = Time.unscaledTime + ModRefreshInterval;
        CachedNegativeMods.Clear();
        CachedBlessingMods.Clear();

        DoubleMod[] allMods = UnityEngine.Object.FindObjectsOfType<DoubleMod>();
        if (allMods == null)
        {
            return;
        }

        for (int i = 0; i < allMods.Length; i++)
        {
            DoubleMod mod = allMods[i];
            if (mod == null || !mod.gameObject.activeInHierarchy)
            {
                continue;
            }

            string tag = mod.gameObject.tag;
            if (tag == "Hex" || tag == "Conjure" || tag == "Bewitch")
            {
                CachedNegativeMods.Add(mod);
            }
            else if (tag == "Blessing")
            {
                CachedBlessingMods.Add(mod);
            }
        }
    }

    private static int CountActiveMods(List<DoubleMod> list)
    {
        int count = 0;
        for (int i = 0; i < list.Count; i++)
        {
            DoubleMod mod = list[i];
            if (mod != null && mod.gameObject.activeInHierarchy)
            {
                count++;
            }
        }

        return count;
    }

    private static bool TryAutoClickMeiClimax(GameManager gm)
    {
        if (_climaxClickedThisWin || gm.ProceedButton == null || !gm.ProceedButton.activeInHierarchy)
        {
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
            return false;
        }

        Button comboBtn = FindButtonCalling(gm.ProceedButton, "ComboCum");
        if (comboBtn == null)
        {
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
            return false;
        }

        if (_climaxReadySince < 0f)
        {
            _climaxReadySince = Time.unscaledTime;
            _climaxReadyFrames = 1;
            return true;
        }

        _climaxReadyFrames++;
        if (_climaxReadyFrames < MinReadyFrames)
        {
            return true;
        }

        if (Time.unscaledTime - _climaxReadySince < ToolBoxPlugin.AutoEnduranceDelay.Value)
        {
            return true;
        }

        _climaxClickedThisWin = true;
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;

        ToolBoxPlugin.Log?.LogInfo("[AutoYuMei] 阿美进度条完成，自动点击「高潮！」");
        comboBtn.onClick.Invoke();
        return true;
    }

    private static void TryAutoClickMeiAgain(YuMeiManager mgr)
    {
        if (Time.frameCount == _lastAgainClickFrame)
        {
            return;
        }

        if (_againReadySince < 0f && Time.unscaledTime < _nextBtnScanTime)
        {
            return;
        }

        _nextBtnScanTime = Time.unscaledTime + ScanInterval;

        Button againBtn = null;
        if (mgr.songResetter != null &&
            mgr.songResetter.againButton != null &&
            mgr.songResetter.againButton.activeInHierarchy)
        {
            Button candidate = mgr.songResetter.againButton.GetComponent<Button>();
            if (candidate != null && candidate.enabled && candidate.interactable)
            {
                againBtn = candidate;
            }
        }

        if (againBtn == null)
        {
            againBtn = FindActivePlayAgainButton();
        }

        if (againBtn == null)
        {
            _againReadySince = -1f;
            _againReadyFrames = 0;
            return;
        }

        if (_againReadySince < 0f)
        {
            _againReadySince = Time.unscaledTime;
            _againReadyFrames = 1;
            return;
        }

        _againReadyFrames++;
        if (_againReadyFrames < MinReadyFrames)
        {
            return;
        }

        if (Time.unscaledTime - _againReadySince < ToolBoxPlugin.AutoEnduranceDelay.Value)
        {
            return;
        }

        _lastAgainClickFrame = Time.frameCount;
        _againReadySince = -1f;
        _againReadyFrames = 0;

        ToolBoxPlugin.Log?.LogInfo("[AutoYuMei] 自动点击阿美「再次！」继续刷取祝福道具");
        againBtn.onClick.Invoke();
    }

    private static Button FindActivePlayAgainButton()
    {
        Button[] buttons = UnityEngine.Object.FindObjectsOfType<Button>();
        if (buttons == null)
        {
            return null;
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null || !btn.gameObject.activeInHierarchy || !btn.enabled || !btn.interactable)
            {
                continue;
            }

            int count = btn.onClick.GetPersistentEventCount();
            for (int j = 0; j < count; j++)
            {
                if (btn.onClick.GetPersistentMethodName(j) == "PlayAgain" &&
                    btn.onClick.GetPersistentTarget(j) is StartSongOverEran)
                {
                    return btn;
                }
            }
        }

        return null;
    }

    private static Button FindButtonCalling(GameObject root, string methodName)
    {
        Button[] buttons = root.GetComponentsInChildren<Button>(false);
        if (buttons == null)
        {
            return null;
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null || !btn.gameObject.activeInHierarchy || !btn.enabled || !btn.interactable)
            {
                continue;
            }

            int count = btn.onClick.GetPersistentEventCount();
            for (int j = 0; j < count; j++)
            {
                if (btn.onClick.GetPersistentMethodName(j) == methodName)
                {
                    return btn;
                }
            }
        }

        return null;
    }

    private static void ResetRoundButtons()
    {
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;
        _againReadySince = -1f;
        _againReadyFrames = 0;
    }
}
