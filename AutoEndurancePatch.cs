using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

[HarmonyPatch(typeof(GameManager), "Update")]
internal static class AutoEnduranceClimaxPatch
{
    private const int MinReadyFrames = 2;

    private static int _trackedGmId = -1;
    private static int _trackedCumCount = -1;
    private static float _readySince = -1f;
    private static int _readyFrames;
    private static int _lastClickedCumCount = -1;
    private static int _lastClickFrame = -1;

    internal static void ResetState()
    {
        _trackedGmId = -1;
        _trackedCumCount = -1;
        _readySince = -1f;
        _readyFrames = 0;
        _lastClickedCumCount = -1;
        _lastClickFrame = -1;
    }

    private static void Postfix(GameManager __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoEndurance.Value || __instance == null ||
            AutoEranPatch.IsEranSceneActive || AutoNammiPatch.IsNammiSceneActive || AutoYuMeiPatch.IsYuMeiSceneActive)
        {
            ResetPending();
            return;
        }

        // Only act when a round has just been won, ProceedButton is visible, and we haven't completed all 3 climax rounds yet.
        if (!__instance.hasWon || __instance.cumCount >= 3 ||
            __instance.ProceedButton == null || !__instance.ProceedButton.activeInHierarchy)
        {
            ResetPending();
            return;
        }

        if (Time.frameCount == _lastClickFrame)
        {
            return;
        }

        int gmId = __instance.GetInstanceID();
        if (gmId != _trackedGmId)
        {
            _trackedGmId = gmId;
            _trackedCumCount = -1;
            _lastClickedCumCount = -1;
            ResetPending();
        }

        if (__instance.cumCount == _lastClickedCumCount)
        {
            return;
        }

        // Only match buttons whose UnityEvent calls GameManager.ComboCum (endurance mode only; normal 1-round stages call PlayCum/LoadCampsite).
        Button comboBtn = FindComboCumButton(__instance.ProceedButton);
        if (comboBtn == null)
        {
            ResetPending();
            return;
        }

        if (_trackedCumCount != __instance.cumCount || _readySince < 0f)
        {
            _trackedCumCount = __instance.cumCount;
            _readySince = Time.unscaledTime;
            _readyFrames = 1;
            return;
        }

        _readyFrames++;
        if (_readyFrames < MinReadyFrames)
        {
            return;
        }

        if (Time.unscaledTime - _readySince < ToolBoxPlugin.AutoEnduranceDelay.Value)
        {
            return;
        }

        _lastClickedCumCount = __instance.cumCount;
        _lastClickFrame = Time.frameCount;
        ResetPending();

        ToolBoxPlugin.Log?.LogInfo($"[AutoEndurance] 第 {__instance.cumCount + 1}/3 轮结束，自动点击「高潮！」");
        comboBtn.onClick.Invoke();
    }

    private static Button FindComboCumButton(GameObject proceedRoot)
    {
        Button[] buttons = proceedRoot.GetComponentsInChildren<Button>(false);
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

            if (HasPersistentMethod(btn, "ComboCum"))
            {
                return btn;
            }
        }

        return null;
    }

    private static bool HasPersistentMethod(Button btn, string methodName)
    {
        int count = btn.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (btn.onClick.GetPersistentMethodName(i) == methodName)
            {
                return true;
            }
        }

        return false;
    }

    private static void ResetPending()
    {
        _readySince = -1f;
        _readyFrames = 0;
    }
}

[HarmonyPatch(typeof(StartSongOver), "Update")]
internal static class AutoEnduranceAgainPatch
{
    private static void Postfix(StartSongOver __instance, bool ___frameEnabled)
    {
        AutoEnduranceAgainHelper.Tick(__instance, __instance.againButton, __instance.finishButton, ___frameEnabled);
    }
}

[HarmonyPatch(typeof(StartSongOverEran), "Update")]
internal static class AutoEnduranceAgainEranPatch
{
    private static void Postfix(StartSongOverEran __instance, bool ___frameEnabled)
    {
        AutoEnduranceAgainHelper.Tick(__instance, __instance.againButton, __instance.finishButton, ___frameEnabled);
    }
}

internal static class AutoEnduranceAgainHelper
{
    private const int MinReadyFrames = 2;

    private static int _trackedOwnerId = -1;
    private static int _trackedCumCount = -1;
    private static float _readySince = -1f;
    private static int _readyFrames;
    private static int _lastClickedCumCount = -1;
    private static int _lastClickFrame = -1;

    internal static void ResetState()
    {
        _trackedOwnerId = -1;
        _trackedCumCount = -1;
        _readySince = -1f;
        _readyFrames = 0;
        _lastClickedCumCount = -1;
        _lastClickFrame = -1;
    }

    internal static void Tick(MonoBehaviour owner, GameObject againObj, GameObject finishObj, bool frameEnabled)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoEndurance.Value || owner == null || !frameEnabled || !owner.gameObject.activeInHierarchy ||
            AutoYuMeiPatch.IsYuMeiSceneActive)
        {
            ResetPending();
            return;
        }

        GameManager gm = GameManager.instance;
        if (gm == null)
        {
            ResetPending();
            return;
        }

        // Stop cleanly at the "完成" button after 3 rounds (or forced ending) so the player can enter the score screen manually.
        if (gm.cumCount >= 3 || (finishObj != null && finishObj.activeInHierarchy))
        {
            ResetPending();
            return;
        }

        if (againObj == null || !againObj.activeInHierarchy)
        {
            ResetPending();
            return;
        }

        if (Time.frameCount == _lastClickFrame)
        {
            return;
        }

        int ownerId = owner.GetInstanceID();
        if (ownerId != _trackedOwnerId)
        {
            _trackedOwnerId = ownerId;
            _trackedCumCount = -1;
            _lastClickedCumCount = -1;
            ResetPending();
        }

        if (gm.cumCount == _lastClickedCumCount)
        {
            return;
        }

        Button againBtn = againObj.GetComponent<Button>();
        if (againBtn == null || !againBtn.enabled || !againBtn.interactable)
        {
            ResetPending();
            return;
        }

        if (_trackedCumCount != gm.cumCount || _readySince < 0f)
        {
            _trackedCumCount = gm.cumCount;
            _readySince = Time.unscaledTime;
            _readyFrames = 1;
            return;
        }

        _readyFrames++;
        if (_readyFrames < MinReadyFrames)
        {
            return;
        }

        if (Time.unscaledTime - _readySince < ToolBoxPlugin.AutoEnduranceDelay.Value)
        {
            return;
        }

        _lastClickedCumCount = gm.cumCount;
        _lastClickFrame = Time.frameCount;
        ResetPending();

        ToolBoxPlugin.Log?.LogInfo($"[AutoEndurance] 自动点击「再次！{gm.cumCount}/3」，进入下一轮");
        againBtn.onClick.Invoke();
    }

    private static void ResetPending()
    {
        _readySince = -1f;
        _readyFrames = 0;
    }
}

[HarmonyPatch(typeof(NammiCrowdBar), "Update")]
internal static class NammiBarTrackerPatch
{
    private static void Postfix(NammiCrowdBar __instance, bool ___gameWon)
    {
        AutoNammiPatch.TrackBar(__instance, ___gameWon);
    }
}

/// <summary>
/// Automates Nammi's multi-round crowd-satisfaction stage (level59 / level87):
/// 1. Clicks "高潮！" (ComboProceed / ComboCum) after each round (supports > 3 rounds).
/// 2. Clicks "再次！" (standalone Button calling StartSongOverEran.PlayAgain).
/// 3. Stops cleanly once NammiCrowdBar marks gameWon == true so final ending stays manual.
/// </summary>
[HarmonyPatch(typeof(GameManager), "Update")]
internal static class AutoNammiPatch
{
    private const int MinReadyFrames = 2;
    private const float ScanInterval = 0.05f;

    private static NammiCrowdBar _activeBar;
    private static bool _barWon;

    private static int _trackedGmId = -1;
    private static float _nextScanTime;

    private static float _climaxReadySince = -1f;
    private static int _climaxReadyFrames;
    private static bool _climaxClickedThisWin;

    private static float _againReadySince = -1f;
    private static int _againReadyFrames;
    private static int _lastAgainClickFrame = -1;

    internal static bool IsNammiSceneActive => _activeBar != null;

    internal static void TrackBar(NammiCrowdBar bar, bool gameWon)
    {
        _activeBar = bar;
        _barWon = gameWon;
    }

    internal static void ResetState()
    {
        _activeBar = null;
        _barWon = false;
        _trackedGmId = -1;
        _nextScanTime = 0f;
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;
        _climaxClickedThisWin = false;
        _againReadySince = -1f;
        _againReadyFrames = 0;
        _lastAgainClickFrame = -1;
    }

    private static void Postfix(GameManager __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoEndurance.Value || __instance == null || !IsNammiSceneActive)
        {
            ResetPending();
            return;
        }

        int gmId = __instance.GetInstanceID();
        if (gmId != _trackedGmId)
        {
            _trackedGmId = gmId;
            _climaxClickedThisWin = false;
            ResetPending();
        }

        if (_barWon)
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

        if (__instance.hasWon && TryAutoClickClimax(__instance))
        {
            return;
        }

        // ComboCum() leaves progress == 100f so hasWon flips back to true while "再次！" is visible;
        // always check for the standalone PlayAgain button once "高潮！" is done.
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

        ToolBoxPlugin.Log?.LogInfo("[AutoNammi] 娜美回合结束，自动点击「高潮！」");
        comboBtn.onClick.Invoke();
        return true;
    }

    private static void TryAutoClickAgain()
    {
        if (Time.frameCount == _lastAgainClickFrame)
        {
            return;
        }

        if (_againReadySince < 0f && Time.unscaledTime < _nextScanTime)
        {
            return;
        }

        _nextScanTime = Time.unscaledTime + ScanInterval;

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

        ToolBoxPlugin.Log?.LogInfo("[AutoNammi] 自动点击娜美「再次！」进入下一轮");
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
        _climaxReadySince = -1f;
        _climaxReadyFrames = 0;
        _againReadySince = -1f;
        _againReadyFrames = 0;
    }
}
