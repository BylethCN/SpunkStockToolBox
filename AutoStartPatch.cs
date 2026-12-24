using System;
using System.Collections.Generic;
using AnyPortrait;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

public enum FufuPositionMode
{
    Random,
    Vaginal,
    Anal
}

public enum LuckyCharmOption
{
    Random,
    YinAndYang,
    Ritual,
    Perception,
    Barrier,
    Sap,
    Needle,
    Glass,
    Guardian,
    Retribution,
    Stamina,
    Seer,
    None
}

[HarmonyPatch(typeof(LuckyCharmMenu), "Update")]
internal static class AutoLuckyCharmPatch
{
    private const int MinReadyFrames = 2;

    private static int _trackedMenuId = -1;
    private static float _readySince = -1f;
    private static int _readyFrames;
    private static int _lastTriggeredMenuId = -1;
    private static int _lastClickFrame = -1;

    private static readonly List<Button> AvailableButtons = new List<Button>(16);

    internal static void ResetState()
    {
        _trackedMenuId = -1;
        _readySince = -1f;
        _readyFrames = 0;
        _lastTriggeredMenuId = -1;
        _lastClickFrame = -1;
    }

    private static void Postfix(LuckyCharmMenu __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoSelectLuckyCharm.Value)
        {
            _readySince = -1f;
            _readyFrames = 0;
            return;
        }

        if (__instance == null || !__instance.gameObject.activeInHierarchy || PlayerPrefs.GetInt("LuckyCharm", 0) <= 0)
        {
            return;
        }

        int menuId = __instance.GetInstanceID();
        if (menuId == _lastTriggeredMenuId || Time.frameCount == _lastClickFrame)
        {
            return;
        }

        if (menuId != _trackedMenuId)
        {
            _trackedMenuId = menuId;
            _readySince = Time.unscaledTime;
            _readyFrames = 1;
            return;
        }

        _readyFrames++;
        if (_readyFrames < MinReadyFrames)
        {
            return;
        }

        if (_readySince < 0f)
        {
            _readySince = Time.unscaledTime;
            return;
        }

        if (Time.unscaledTime - _readySince < ToolBoxPlugin.AutoSelectCardDelay.Value)
        {
            return;
        }

        LuckyCharmOption choice = ToolBoxPlugin.LuckyCharmChoice.Value;
        AvailableButtons.Clear();
        Button preferredBtn = null;
        Button noneBtn = null;

        if (__instance.Buttons != null)
        {
            string targetName = choice.ToString();
            for (int i = 0; i < __instance.Buttons.Count; i++)
            {
                Button btn = __instance.Buttons[i];
                if (btn == null || !btn.gameObject.activeInHierarchy || !btn.enabled || !btn.interactable)
                {
                    continue;
                }

                string name = btn.gameObject.name;
                if (string.Equals(name, "None", StringComparison.OrdinalIgnoreCase))
                {
                    noneBtn = btn;
                }
                else
                {
                    AvailableButtons.Add(btn);
                }

                if (choice != LuckyCharmOption.Random &&
                    string.Equals(name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    preferredBtn = btn;
                }
            }
        }

        _lastTriggeredMenuId = menuId;
        _lastClickFrame = Time.frameCount;
        _readySince = -1f;
        _readyFrames = 0;

        if (choice == LuckyCharmOption.None)
        {
            ToolBoxPlugin.Log?.LogInfo("[自动幸运符] 自动跳过开局幸运符选择");
            if (noneBtn != null)
            {
                noneBtn.onClick.Invoke();
            }
            else
            {
                __instance.UpdateLuckyCharm("None");
            }
            return;
        }

        Button chosen = preferredBtn;
        if (chosen == null && AvailableButtons.Count > 0)
        {
            // When picking randomly, avoid banned modifiers if any unbanned unlocked charm exists.
            List<Button> unbanned = null;
            if (ModBanManager.BannedCount > 0)
            {
                unbanned = new List<Button>(AvailableButtons.Count);
                for (int i = 0; i < AvailableButtons.Count; i++)
                {
                    if (!ModBanManager.IsBanned(AvailableButtons[i].gameObject.name))
                    {
                        unbanned.Add(AvailableButtons[i]);
                    }
                }
            }

            List<Button> pool = (unbanned != null && unbanned.Count > 0) ? unbanned : AvailableButtons;
            chosen = pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        if (chosen != null)
        {
            string chosenZh = TranslateCharmName(chosen.gameObject.name);
            string fallbackNote = choice != LuckyCharmOption.Random && preferredBtn == null
                ? $"（偏好「{ToolBoxLoc.FormatLuckyCharm(choice)}」未解锁，已回退随机）"
                : string.Empty;
            ToolBoxPlugin.Log?.LogInfo($"[自动幸运符] 自动选择开局幸运符: {chosenZh}{fallbackNote}");
            chosen.onClick.Invoke();
        }
        else if (noneBtn != null)
        {
            ToolBoxPlugin.Log?.LogInfo("[自动幸运符] 无可用幸运符，自动跳过");
            noneBtn.onClick.Invoke();
        }
        else
        {
            ToolBoxPlugin.Log?.LogInfo("[自动幸运符] 无可用幸运符，自动跳过");
            __instance.UpdateLuckyCharm("None");
        }
    }

    private static string TranslateCharmName(string rawName)
    {
        return Enum.TryParse(rawName, true, out LuckyCharmOption parsed)
            ? ToolBoxLoc.FormatLuckyCharm(parsed)
            : rawName;
    }
}

[HarmonyPatch(typeof(IntroAnim), "Update")]
internal static class AutoIntroStartPatch
{
    private static int _trackedIntroId = -1;
    private static float _readySince = -1f;
    private static bool _autoStartedThisRound;

    internal static bool AutoStartedThisRound => _autoStartedThisRound;

    internal static void ResetState()
    {
        _trackedIntroId = -1;
        _readySince = -1f;
        _autoStartedThisRound = false;
    }

    private static void Prefix(IntroAnim __instance, apPortrait ___thisPortrait)
    {
        BeatScroller scroller = BeatScroller.instance;
        GameManager gm = GameManager.instance;

        if (gm == null || scroller == null)
        {
            _readySince = -1f;
            return;
        }

        // Reset per-round state whenever a new song / PlayAgain round returns to card selection.
        if (gm.introPlaying)
        {
            _autoStartedThisRound = false;
            _readySince = -1f;
            return;
        }

        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoStartSong.Value)
        {
            _readySince = -1f;
            return;
        }

        if (scroller.hasStarted || __instance.insertInit || gm.hasWon || AutoEranPatch.HasActiveRouteMenu())
        {
            _readySince = -1f;
            return;
        }

        int introId = __instance.GetInstanceID();
        if (introId != _trackedIntroId || _readySince < 0f)
        {
            _trackedIntroId = introId;
            _readySince = Time.unscaledTime;
            if (ToolBoxPlugin.AutoStartSongDelay.Value > 0f)
            {
                return;
            }
        }

        if (Time.unscaledTime - _readySince < ToolBoxPlugin.AutoStartSongDelay.Value)
        {
            return;
        }

        if (___thisPortrait != null)
        {
            ___thisPortrait.CrossFade(gm.collideType + "Insert");
            ___thisPortrait.CrossFadeQueued(gm.collideType + "Collide");
            ___thisPortrait.SetAnimationSpeed(gm.collideType + "Collide", __instance.baseSpeed);
        }

        if (ReadyManager.instance != null)
        {
            ReadyManager.instance.CutIn(Color.yellow, "Ready?");
        }

        __instance.insertInit = true;
        _autoStartedThisRound = true;
        _readySince = -1f;

        ToolBoxPlugin.Log?.LogInfo("[AutoStart] 选卡完成，已自动触发开歌");
    }
}

[HarmonyPatch(typeof(ClickToStart), "Update")]
internal static class AutoClickToStartPatch
{
    private static void Postfix(ClickToStart __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoStartSong.Value || __instance == null)
        {
            return;
        }

        if (AutoIntroStartPatch.AutoStartedThisRound ||
            (BeatScroller.instance != null && BeatScroller.instance.hasStarted))
        {
            __instance.gameObject.SetActive(false);
        }
    }
}

/// <summary>
/// Automatically and randomly picks between position choices (e.g., Fufu's Vaginal / Anal choice)
/// shown after the 3 modifier card tiers. Matches only active, interactable buttons whose onClick
/// UnityEvent invokes both GameManager.ChangeCollideType and CardSelectionHub.IncreaseTier.
/// </summary>
[HarmonyPatch(typeof(GameManager), "Update")]
internal static class AutoPositionChoicePatch
{
    private const int MinReadyFrames = 2;
    private const float ScanInterval = 0.05f;

    private static int _trackedGmId = -1;
    private static int _lastClickedCumCount = -1;
    private static int _lastClickFrame = -1;
    private static float _nextScanTime;
    private static float _readySince = -1f;
    private static int _readyFrames;

    private static readonly List<Button> Candidates = new List<Button>(4);

    internal static void ResetState()
    {
        _trackedGmId = -1;
        _lastClickedCumCount = -1;
        _lastClickFrame = -1;
        _nextScanTime = 0f;
        _readySince = -1f;
        _readyFrames = 0;
    }

    private static void Postfix(GameManager __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoSelectPosition.Value || __instance == null)
        {
            ResetPending();
            return;
        }

        BeatScroller scroller = BeatScroller.instance;
        if (!__instance.introPlaying || __instance.hasWon || (scroller != null && scroller.hasStarted))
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
            _lastClickedCumCount = -1;
            ResetPending();
        }

        if (__instance.cumCount == _lastClickedCumCount)
        {
            return;
        }

        if (_readySince < 0f && Time.unscaledTime < _nextScanTime)
        {
            return;
        }

        _nextScanTime = Time.unscaledTime + ScanInterval;

        CollectChoiceButtons();
        if (Candidates.Count == 0)
        {
            ResetPending();
            return;
        }

        if (_readySince < 0f)
        {
            _readySince = Time.unscaledTime;
            _readyFrames = 1;
            return;
        }

        _readyFrames++;
        if (_readyFrames < MinReadyFrames)
        {
            return;
        }

        if (Time.unscaledTime - _readySince < ToolBoxPlugin.AutoSelectCardDelay.Value)
        {
            return;
        }

        FufuPositionMode posMode = ToolBoxPlugin.FufuPositionChoice.Value;
        Button chosen = PickPositionButton(posMode, out string posReason);
        if (chosen == null || !chosen.gameObject.activeInHierarchy || !chosen.enabled || !chosen.interactable)
        {
            ResetPending();
            return;
        }

        _lastClickedCumCount = __instance.cumCount;
        _lastClickFrame = Time.frameCount;
        ResetPending();

        ToolBoxPlugin.Log?.LogInfo($"[AutoPosition] 福福自动选择姿势: {chosen.gameObject.name}（{posReason}，共 {Candidates.Count} 个可选项）");
        chosen.onClick.Invoke();
    }

    private static Button PickPositionButton(FufuPositionMode mode, out string reason)
    {
        if (mode == FufuPositionMode.Anal)
        {
            for (int i = 0; i < Candidates.Count; i++)
            {
                if (IsAnalButton(Candidates[i]))
                {
                    reason = "固定肛门";
                    return Candidates[i];
                }
            }

            reason = "固定肛门(未解锁回退)";
            return Candidates[0];
        }

        if (mode == FufuPositionMode.Vaginal)
        {
            for (int i = 0; i < Candidates.Count; i++)
            {
                if (!IsAnalButton(Candidates[i]))
                {
                    reason = "固定阴道";
                    return Candidates[i];
                }
            }

            reason = "固定阴道(回退)";
            return Candidates[0];
        }

        reason = "随机";
        return Candidates[UnityEngine.Random.Range(0, Candidates.Count)];
    }

    private static bool IsAnalButton(Button btn)
    {
        return btn != null && btn.gameObject.name.IndexOf("Anal", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void CollectChoiceButtons()
    {
        Candidates.Clear();
        Button[] allButtons = UnityEngine.Object.FindObjectsOfType<Button>();
        if (allButtons == null)
        {
            return;
        }

        for (int i = 0; i < allButtons.Length; i++)
        {
            Button btn = allButtons[i];
            if (btn == null || !btn.gameObject.activeInHierarchy || !btn.enabled || !btn.interactable)
            {
                continue;
            }

            if (IsPositionChoiceButton(btn))
            {
                Candidates.Add(btn);
            }
        }
    }

    private static bool IsPositionChoiceButton(Button btn)
    {
        bool hasChangeCollide = false;
        bool hasIncreaseTier = false;

        int count = btn.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            string method = btn.onClick.GetPersistentMethodName(i);
            if (method == "ChangeCollideType")
            {
                hasChangeCollide = true;
            }
            else if (method == "IncreaseTier")
            {
                hasIncreaseTier = true;
            }

            if (hasChangeCollide && hasIncreaseTier)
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

/// <summary>
/// Automatically dismisses pre-song mechanic/tutorial popups (e.g., Nammi's "准备好！" / "Ready!" modal)
/// shown before LuckyCharm / CardSelectionHub opens.
/// </summary>
[HarmonyPatch(typeof(GameManager), "Update")]
internal static class AutoReadyTutorialPatch
{
    private const int MinReadyFrames = 2;
    private const float ScanInterval = 0.08f;

    private static int _trackedBtnId = -1;
    private static int _lastClickedBtnId = -1;
    private static int _lastClickFrame = -1;
    private static float _nextScanTime;
    private static float _readySince = -1f;
    private static int _readyFrames;

    internal static void ResetState()
    {
        _trackedBtnId = -1;
        _lastClickedBtnId = -1;
        _lastClickFrame = -1;
        _nextScanTime = 0f;
        _readySince = -1f;
        _readyFrames = 0;
    }

    private static void Postfix(GameManager __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoStartSong.Value || __instance == null)
        {
            ResetPending();
            return;
        }

        if (!__instance.introPlaying || __instance.hasWon)
        {
            ResetPending();
            return;
        }

        BeatScroller scroller = BeatScroller.instance;
        if (scroller != null && (scroller.hasStarted || scroller.isPaused))
        {
            ResetPending();
            return;
        }

        if (TestStages.instance != null && TestStages.instance.isSandbox)
        {
            ResetPending();
            return;
        }

        if (Time.frameCount == _lastClickFrame)
        {
            return;
        }

        if (_readySince < 0f && Time.unscaledTime < _nextScanTime)
        {
            return;
        }

        _nextScanTime = Time.unscaledTime + ScanInterval;

        Button readyBtn = FindReadyTutorialButton();
        if (readyBtn == null)
        {
            ResetPending();
            return;
        }

        int btnId = readyBtn.GetInstanceID();
        if (btnId == _lastClickedBtnId)
        {
            return;
        }

        if (btnId != _trackedBtnId || _readySince < 0f)
        {
            _trackedBtnId = btnId;
            _readySince = Time.unscaledTime;
            _readyFrames = 1;
            return;
        }

        _readyFrames++;
        if (_readyFrames < MinReadyFrames)
        {
            return;
        }

        if (Time.unscaledTime - _readySince < ToolBoxPlugin.AutoSelectCardDelay.Value)
        {
            return;
        }

        _lastClickedBtnId = btnId;
        _lastClickFrame = Time.frameCount;
        ResetPending();

        ToolBoxPlugin.Log?.LogInfo($"[AutoStart] 自动点击开局说明「准备好！」按钮 ({readyBtn.gameObject.name})");
        readyBtn.onClick.Invoke();
    }

    private static Button FindReadyTutorialButton()
    {
        Button[] allButtons = UnityEngine.Object.FindObjectsOfType<Button>();
        if (allButtons == null)
        {
            return null;
        }

        for (int i = 0; i < allButtons.Length; i++)
        {
            Button btn = allButtons[i];
            if (btn == null || !btn.gameObject.activeInHierarchy || !btn.enabled || !btn.interactable)
            {
                continue;
            }

            if (IsReadyTutorialButton(btn))
            {
                return btn;
            }
        }

        return null;
    }

    private static bool IsReadyTutorialButton(Button btn)
    {
        if (btn.GetComponent<CardSelection>() != null ||
            btn.GetComponent<CorruptionButton>() != null ||
            btn.GetComponentInParent<PauseMenuToggle>() != null ||
            btn.GetComponentInParent<SandBoxUI>() != null)
        {
            return false;
        }

        int count = btn.onClick.GetPersistentEventCount();
        if (count == 0)
        {
            return false;
        }

        bool hasSetActive = false;
        bool activatesIntroMenu = false;

        for (int i = 0; i < count; i++)
        {
            string method = btn.onClick.GetPersistentMethodName(i);
            if (string.IsNullOrEmpty(method))
            {
                continue;
            }

            if (method == "SetActive")
            {
                hasSetActive = true;
                if (btn.onClick.GetPersistentTarget(i) is GameObject targetGo && !targetGo.activeSelf)
                {
                    if (targetGo.GetComponentInChildren<LuckyCharmMenu>(true) != null ||
                        targetGo.GetComponentInChildren<CardSelectionHub>(true) != null ||
                        targetGo.GetComponentInChildren<CorruptionButton>(true) != null)
                    {
                        activatesIntroMenu = true;
                    }
                }
            }
            else if (method.IndexOf("Quit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     method.IndexOf("Load", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     method.IndexOf("Retry", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     method == "ComboCum" ||
                     method == "PlayCum" ||
                     method == "PlayCumAlt" ||
                     method == "PlayAgain" ||
                     method == "UpdateLuckyCharm" ||
                     method == "SpawnMod" ||
                     method == "ReRollCurrentTier")
            {
                return false;
            }
        }

        if (!hasSetActive)
        {
            return false;
        }

        if (activatesIntroMenu)
        {
            return true;
        }

        // Fallback: match localized "准备好！" / "Ready!" label on a pure SetActive tutorial button.
        Text[] texts = btn.GetComponentsInChildren<Text>(false);
        if (texts != null)
        {
            for (int i = 0; i < texts.Length; i++)
            {
                Text t = texts[i];
                if (t == null || string.IsNullOrEmpty(t.text))
                {
                    continue;
                }

                string normalized = t.text.Trim().TrimEnd('!', '！', '?', '？', '.', '。').Trim();
                if (normalized == "准备好" ||
                    string.Equals(normalized, "ready", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "i'm ready", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalized, "im ready", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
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
