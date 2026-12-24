using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

public enum EranRouteMode
{
    RandomLocked,
    Corruption,
    Purification
}

[HarmonyPatch(typeof(EranCorruptionBar), "Update")]
internal static class EranBarTrackerPatch
{
    private static void Postfix(EranCorruptionBar __instance, bool ___gameWon)
    {
        AutoEranPatch.TrackBar(__instance, ___gameWon);
    }
}

/// <summary>
/// Automates Eran's multi-round corruption/purification stage:
/// 1. Picks Corruption or Purification route (RandomLocked / Corruption / Purification),
///    always choosing the highest unlocked tier (+2/+1.5/+1 or -2/-1.5/-1) on the locked route.
/// 2. Automatically clicks "高潮！" (ComboProceed / ComboCum) across unlimited rounds until the bar finishes.
/// 3. Automatically clicks the "再次！" button wired to StartSongOverEran.PlayAgain.
/// 4. Stops cleanly once EranCorruptionBar marks gameWon == true so the final ending stays manual.
/// </summary>
[HarmonyPatch(typeof(GameManager), "Update")]
internal static class AutoEranPatch
{
    private const int MinReadyFrames = 3;
    private const float ScanInterval = 0.05f;

    private static EranCorruptionBar _activeBar;
    private static bool _barWon;

    private static int _trackedGmId = -1;
    private static bool _routeRolled;
    private static bool _rolledCorrupt;

    private static float _nextRouteScanTime;
    private static float _nextAgainScanTime;
    private static float _routeReadySince = -1f;
    private static int _routeReadyFrames;
    private static int _lastRouteClickFrame = -1;

    private static float _climaxReadySince = -1f;
    private static int _climaxReadyFrames;
    private static bool _climaxClickedThisWin;

    private static float _againReadySince = -1f;
    private static int _againReadyFrames;
    private static int _lastAgainClickFrame = -1;

    private static bool _hasActiveRouteMenu;
    private static int _routeMenuCheckFrame = -1;

    private static readonly List<CorruptionButton> ActiveRouteButtons = new List<CorruptionButton>(8);

    internal static bool IsEranSceneActive
    {
        get
        {
            if (_activeBar != null)
            {
                return true;
            }

            GameManager gm = GameManager.instance;
            return gm != null && gm.thePortrait != null &&
                   gm.thePortrait.name.IndexOf("Eran", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    internal static void TrackBar(EranCorruptionBar bar, bool gameWon)
    {
        _activeBar = bar;
        _barWon = gameWon;
    }

    internal static void ResetState()
    {
        _activeBar = null;
        _barWon = false;
        _trackedGmId = -1;
        _routeRolled = false;
        _rolledCorrupt = false;
        _nextRouteScanTime = 0f;
        _nextAgainScanTime = 0f;
        _routeReadySince = -1f;
        _routeReadyFrames = 0;
        _lastRouteClickFrame = -1;
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;
        _climaxClickedThisWin = false;
        _againReadySince = -1f;
        _againReadyFrames = 0;
        _lastAgainClickFrame = -1;
        _hasActiveRouteMenu = false;
        _routeMenuCheckFrame = -1;
    }

    /// <summary>
    /// Returns true while Eran's Corruption/Purification choice UI is visible on screen,
    /// so AutoIntroStartPatch waits for the route to be selected before starting the song.
    /// </summary>
    internal static bool HasActiveRouteMenu()
    {
        if (!IsEranSceneActive)
        {
            return false;
        }

        if (_routeMenuCheckFrame == Time.frameCount)
        {
            return _hasActiveRouteMenu;
        }

        _routeMenuCheckFrame = Time.frameCount;
        CorruptionButton[] buttons = UnityEngine.Object.FindObjectsOfType<CorruptionButton>();
        if (buttons != null)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && buttons[i].gameObject.activeInHierarchy)
                {
                    _hasActiveRouteMenu = true;
                    return true;
                }
            }
        }

        _hasActiveRouteMenu = false;
        return false;
    }

    private static void Postfix(GameManager __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoEran.Value || __instance == null || !IsEranSceneActive)
        {
            ResetPending();
            return;
        }

        int gmId = __instance.GetInstanceID();
        if (gmId != _trackedGmId)
        {
            _trackedGmId = gmId;
            _routeRolled = false;
            _climaxClickedThisWin = false;
            ResetPending();
        }

        // Stop all automation once Eran's Corruption/Purification bar reaches the ending.
        if (_activeBar != null && _barWon)
        {
            ResetPending();
            return;
        }

        if (!__instance.hasWon)
        {
            _climaxClickedThisWin = false;
            _climaxReadySince = -1f;
            _climaxReadyFrames = 0;
        }

        BeatScroller scroller = BeatScroller.instance;
        bool songPlaying = scroller != null && scroller.hasStarted && !__instance.hasWon;

        // 1. Auto-select Corruption / Purification route button whenever the choice menu is visible.
        if (!songPlaying)
        {
            if (TryAutoSelectRoute(__instance))
            {
                return;
            }
        }
        else
        {
            _routeReadySince = -1f;
            _routeReadyFrames = 0;
        }

        // 2. Auto-click "高潮！" (ComboProceed / ComboCum) after each round (supports > 3 rounds).
        if (__instance.hasWon && TryAutoClickClimax(__instance))
        {
            return;
        }

        // 3. Auto-click "再次！" (Button wired to StartSongOverEran.PlayAgain) between rounds.
        // Note: ComboCum() leaves progress == 100f so hasWon flips back to true while "再次！" is visible;
        // therefore this must run regardless of hasWon once "高潮！" has already been clicked.
        if (!__instance.introPlaying)
        {
            TryAutoClickAgain();
        }
        else
        {
            _againReadySince = -1f;
            _againReadyFrames = 0;
        }
    }

    private static bool TryAutoSelectRoute(GameManager gm)
    {
        if (Time.frameCount == _lastRouteClickFrame)
        {
            return true;
        }

        if (_routeReadySince < 0f && Time.unscaledTime < _nextRouteScanTime)
        {
            return false;
        }

        _nextRouteScanTime = Time.unscaledTime + ScanInterval;

        ActiveRouteButtons.Clear();
        CorruptionButton[] all = UnityEngine.Object.FindObjectsOfType<CorruptionButton>();
        if (all != null)
        {
            for (int i = 0; i < all.Length; i++)
            {
                CorruptionButton cb = all[i];
                if (cb != null && cb.gameObject.activeInHierarchy)
                {
                    ActiveRouteButtons.Add(cb);
                }
            }
        }

        _routeMenuCheckFrame = Time.frameCount;
        _hasActiveRouteMenu = ActiveRouteButtons.Count > 0;

        if (ActiveRouteButtons.Count == 0)
        {
            _routeReadySince = -1f;
            _routeReadyFrames = 0;
            return false;
        }

        // Wait a few frames + AutoSelectCardDelay so CorruptionCheck.Update() has unlocked x2/x3 buttons.
        if (_routeReadySince < 0f)
        {
            _routeReadySince = Time.unscaledTime;
            _routeReadyFrames = 1;
            return true;
        }

        _routeReadyFrames++;
        if (_routeReadyFrames < MinReadyFrames)
        {
            return true;
        }

        if (Time.unscaledTime - _routeReadySince < ToolBoxPlugin.AutoSelectCardDelay.Value)
        {
            return true;
        }

        bool wantCorrupt = ResolveTargetRoute(gm);

        Button bestBtn = null;
        int bestTier = -1;
        string bestLabel = string.Empty;

        for (int i = 0; i < ActiveRouteButtons.Count; i++)
        {
            CorruptionButton cb = ActiveRouteButtons[i];
            if (cb.isCor != wantCorrupt)
            {
                continue;
            }

            Button btn = cb.GetComponent<Button>();
            if (btn == null || !btn.enabled || !btn.interactable)
            {
                continue;
            }

            int tier = GetCorruptionTier(btn, out string methodName);
            if (tier > bestTier)
            {
                bestTier = tier;
                bestBtn = btn;
                bestLabel = string.IsNullOrEmpty(methodName) ? cb.gameObject.name : methodName;
            }
        }

        // Safety fallback: if no button in the target row is interactable, try any interactable CorruptionButton.
        if (bestBtn == null)
        {
            for (int i = 0; i < ActiveRouteButtons.Count; i++)
            {
                CorruptionButton cb = ActiveRouteButtons[i];
                Button btn = cb.GetComponent<Button>();
                if (btn == null || !btn.enabled || !btn.interactable)
                {
                    continue;
                }

                int tier = GetCorruptionTier(btn, out string methodName);
                if (tier > bestTier)
                {
                    bestTier = tier;
                    bestBtn = btn;
                    bestLabel = string.IsNullOrEmpty(methodName) ? cb.gameObject.name : methodName;
                }
            }
        }

        if (bestBtn == null)
        {
            return true;
        }

        _lastRouteClickFrame = Time.frameCount;
        _routeReadySince = -1f;
        _routeReadyFrames = 0;
        _hasActiveRouteMenu = false;

        string routeName = wantCorrupt ? "腐败" : "净化";
        ToolBoxPlugin.Log?.LogInfo($"[AutoEran] 自动选择「{routeName}」路线最高可用档位: {bestLabel} (档位 {bestTier})");
        bestBtn.onClick.Invoke();
        return true;
    }

    private static bool ResolveTargetRoute(GameManager gm)
    {
        EranRouteMode mode = ToolBoxPlugin.EranRoute.Value;
        if (mode == EranRouteMode.Corruption)
        {
            return true;
        }

        if (mode == EranRouteMode.Purification)
        {
            return false;
        }

        // RandomLocked: honor an already-established route (e.g. if player manually chose round 1),
        // otherwise roll once per stage and lock to that direction for all subsequent rounds.
        if (gm.corruptionRate > 0.01f || gm.corruption > 0.01f)
        {
            _routeRolled = true;
            _rolledCorrupt = true;
            return true;
        }

        if (gm.corruptionRate < -0.01f || gm.corruption < -0.01f)
        {
            _routeRolled = true;
            _rolledCorrupt = false;
            return false;
        }

        if (!_routeRolled)
        {
            _rolledCorrupt = UnityEngine.Random.value < 0.5f;
            _routeRolled = true;
        }

        return _rolledCorrupt;
    }

    private static int GetCorruptionTier(Button btn, out string matchedMethod)
    {
        matchedMethod = string.Empty;
        int count = btn.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            string m = btn.onClick.GetPersistentMethodName(i);
            switch (m)
            {
                case "Corruption3":
                case "Purification3":
                    matchedMethod = m;
                    return 3;
                case "Corruption2":
                case "Purification2":
                case "GauntletCor2":
                case "GauntletPur2":
                    matchedMethod = m;
                    return 2;
                case "Corruption1":
                case "Purification1":
                case "GauntletCor1":
                case "GauntletPur1":
                    matchedMethod = m;
                    return 1;
            }
        }

        return 0;
    }

    private static bool TryAutoClickClimax(GameManager gm)
    {
        if (_climaxClickedThisWin)
        {
            return false;
        }

        Button comboBtn = null;
        if (_activeBar != null && _activeBar.ComboProceed != null && _activeBar.ComboProceed.activeInHierarchy)
        {
            comboBtn = FindButtonCalling(_activeBar.ComboProceed, "ComboCum");
        }

        if (comboBtn == null && gm.ProceedButton != null && gm.ProceedButton.activeInHierarchy)
        {
            comboBtn = FindButtonCalling(gm.ProceedButton, "ComboCum");
        }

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

        ToolBoxPlugin.Log?.LogInfo("[AutoEran] 伊兰回合结束，自动点击「高潮！」");
        comboBtn.onClick.Invoke();
        return true;
    }

    private static void TryAutoClickAgain()
    {
        if (Time.frameCount == _lastAgainClickFrame)
        {
            return;
        }

        if (_againReadySince < 0f && Time.unscaledTime < _nextAgainScanTime)
        {
            return;
        }

        _nextAgainScanTime = Time.unscaledTime + ScanInterval;

        Button playAgainBtn = FindActivePlayAgainButton();
        if (playAgainBtn == null)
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

        ToolBoxPlugin.Log?.LogInfo("[AutoEran] 自动点击伊兰「再次！」进入下一轮");
        playAgainBtn.onClick.Invoke();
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

    private static void ResetPending()
    {
        _routeReadySince = -1f;
        _routeReadyFrames = 0;
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;
        _againReadySince = -1f;
        _againReadyFrames = 0;
        _hasActiveRouteMenu = false;
    }
}
