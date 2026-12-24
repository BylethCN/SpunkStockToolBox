using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

public enum CardSelectMode
{
    HighestMultiplier,
    Random
}

[HarmonyPatch(typeof(CardSelectionHub), "Update")]
internal static class AutoCardSelectPatch
{
    private const int MinReadyFrames = 2;

    private static int _trackedHubId = -1;
    private static int _trackedTier = -1;
    private static float _readySince = -1f;
    private static int _readyFrames;
    private static int _lastClickFrame = -1;

    private static readonly List<CardSelection> ReadyCards = new List<CardSelection>(8);
    private static readonly List<CardSelection> BestCards = new List<CardSelection>(8);

    internal static void ResetState()
    {
        _trackedHubId = -1;
        _trackedTier = -1;
        _readySince = -1f;
        _readyFrames = 0;
        _lastClickFrame = -1;
    }

    private static void Postfix(CardSelectionHub __instance)
    {
        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoSelectCard.Value)
        {
            ResetTracking();
            return;
        }

        if (__instance == null || !__instance.gameObject.activeInHierarchy ||
            __instance.tiers == null || __instance.selectedTier < 0 || __instance.selectedTier >= __instance.tiers.Length)
        {
            ResetTracking();
            return;
        }

        if (Time.frameCount == _lastClickFrame)
        {
            return;
        }

        GameObject tierObj = __instance.tiers[__instance.selectedTier];
        if (tierObj == null || !tierObj.activeInHierarchy)
        {
            ResetTracking();
            return;
        }

        int hubId = __instance.GetInstanceID();
        if (hubId != _trackedHubId || __instance.selectedTier != _trackedTier)
        {
            _trackedHubId = hubId;
            _trackedTier = __instance.selectedTier;
            _readySince = -1f;
            _readyFrames = 0;
        }

        CardSelection[] cards = tierObj.GetComponentsInChildren<CardSelection>(false);
        if (cards == null || cards.Length == 0)
        {
            ResetTracking();
            return;
        }

        ReadyCards.Clear();
        for (int i = 0; i < cards.Length; i++)
        {
            CardSelection card = cards[i];
            if (card == null || !card.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (!card.faceUp || card.modRoller == null || card.modRoller.curMod == null)
            {
                _readySince = -1f;
                _readyFrames = 0;
                return;
            }

            Button btn = card.GetComponent<Button>();
            if (btn == null || !btn.enabled || !btn.interactable)
            {
                _readySince = -1f;
                _readyFrames = 0;
                return;
            }

            ReadyCards.Add(card);
        }

        if (ReadyCards.Count == 0)
        {
            ResetTracking();
            return;
        }

        // Wait at least 2 ready frames so CardSelection.CheckPartnerCards() deduplication has settled.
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

        CardSelectMode mode = ToolBoxPlugin.AutoSelectCardMode.Value;
        CardSelection chosen = null;
        string modeLabel = null;

        if (ToolBoxPlugin.AutoYuMei.Value && AutoYuMeiPatch.IsYuMeiSceneActive)
        {
            chosen = FindBlessingCard(ReadyCards);
            if (chosen != null)
            {
                modeLabel = "余与阿美专用优先";
            }
        }

        if (chosen == null && AutoSamga3Patch.TryPickCard(ReadyCards, mode, out CardSelection samga3Card, out bool waitForManualFirst, out string samga3Label))
        {
            if (waitForManualFirst)
            {
                _readySince = -1f;
                _readyFrames = 0;
                return;
            }

            chosen = samga3Card;
            modeLabel = samga3Label;
        }

        if (chosen == null)
        {
            chosen = mode == CardSelectMode.HighestMultiplier
                ? PickHighestMultiplier(ReadyCards)
                : ReadyCards[UnityEngine.Random.Range(0, ReadyCards.Count)];
            modeLabel = mode == CardSelectMode.HighestMultiplier ? "最高倍率" : "随机";
        }

        if (chosen == null)
        {
            return;
        }

        Button chosenButton = chosen.GetComponent<Button>();
        if (chosenButton == null || !chosenButton.enabled || !chosenButton.interactable)
        {
            return;
        }

        string modName = chosen.modRoller != null && chosen.modRoller.curMod != null
            ? chosen.modRoller.curMod.name
            : chosen.name;
        float chosenMult = GetCardMultiplier(chosen);

        ToolBoxPlugin.Log?.LogInfo($"[AutoCard] 第 {__instance.selectedTier + 1} 层自动选择: {modName} (x{chosenMult:0.#}) [{modeLabel}]");

        _lastClickFrame = Time.frameCount;
        _readySince = -1f;
        _readyFrames = 0;

        // Invoke Button.onClick so SpawnMod, IncreaseTier, and stage-specific hooks (e.g. Samga3SongSetter) all execute normally.
        chosenButton.onClick.Invoke();
    }

    private static CardSelection FindBlessingCard(List<CardSelection> cards)
    {
        for (int i = 0; i < cards.Count; i++)
        {
            CardSelection card = cards[i];
            if (card != null && card.modRoller != null && card.modRoller.curMod != null &&
                string.Equals(card.modRoller.curMod.name, "Blessing", System.StringComparison.OrdinalIgnoreCase))
            {
                return card;
            }
        }

        return null;
    }

    internal static CardSelection PickHighestMultiplier(List<CardSelection> cards)
    {
        float bestMult = float.NegativeInfinity;
        BestCards.Clear();

        for (int i = 0; i < cards.Count; i++)
        {
            CardSelection card = cards[i];
            float mult = GetCardMultiplier(card);
            if (mult > bestMult + 0.001f)
            {
                bestMult = mult;
                BestCards.Clear();
                BestCards.Add(card);
            }
            else if (Mathf.Abs(mult - bestMult) <= 0.001f)
            {
                BestCards.Add(card);
            }
        }

        if (BestCards.Count == 0)
        {
            return null;
        }

        // Break ties randomly among cards sharing the highest multiplier.
        return BestCards[UnityEngine.Random.Range(0, BestCards.Count)];
    }

    internal static float GetCardMultiplier(CardSelection card)
    {
        if (card == null || card.modRoller == null)
        {
            return 1f;
        }

        ModRoll roller = card.modRoller;
        float textMult = 0f;
        if (roller.multipierText != null && !string.IsNullOrEmpty(roller.multipierText.text))
        {
            string raw = roller.multipierText.text.Trim().TrimStart('x', 'X', '+');
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && parsed > 0f)
            {
                textMult = parsed;
            }
        }

        float nameMult = 1f;
        if (roller.curMod != null)
        {
            nameMult = GetKnownModMultiplier(roller.curMod.name);
        }

        return Mathf.Max(textMult, nameMult);
    }

    private static float GetKnownModMultiplier(string modName)
    {
        switch (modName)
        {
            case "Doom":
                return 2.0f;
            case "Double":
            case "Fission":
            case "Gravity":
            case "Ghost":
            case "Hold":
                return 1.5f;
            case "TempoUp":
            case "Mini":
            case "Mine":
            case "Nitros":
            case "Whip":
                return 1.2f;
            default:
                return 1.0f;
        }
    }

    private static void ResetTracking()
    {
        _readySince = -1f;
        _readyFrames = 0;
    }
}
