using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SpunkStockToolBox;

public enum Samga3RouteMode
{
    ManualFirst,
    RandomLocked,
    Dom,
    Sub
}

/// <summary>
/// Controls Samga 3 (level95) Sub vs Dom branching across all 3 rounds:
/// - Tracks the active neutral Samga3SongSetter and locks the chosen route on the first card
///   (whether clicked manually by the player or auto-selected).
/// - In ManualFirst mode, AutoCardSelectPatch pauses on the very first card until the player
///   picks either 1-star (Sub) or 2~4-star (Dom), then automatically picks matching cards for
///   the rest of all 3 rounds.
/// - Also supports RandomLocked, Dom (固定支配), and Sub (固定服从) modes.
/// </summary>
[HarmonyPatch(typeof(Samga3SongSetter))]
internal static class AutoSamga3Patch
{
    private static Samga3SongSetter _activeSetter;
    private static bool _searchedThisScene;
    private static bool? _lockedIsDom;
    private static bool _shownManualToast;

    private static readonly List<CardSelection> FilteredCards = new List<CardSelection>(8);

    internal static bool IsSamga3RouteSceneActive
    {
        get
        {
            if (_activeSetter == null && !_searchedThisScene)
            {
                _searchedThisScene = true;
                _activeSetter = UnityEngine.Object.FindObjectOfType<Samga3SongSetter>();
            }

            return _activeSetter != null && _activeSetter.neutralScene;
        }
    }

    internal static bool? LockedIsDom => _lockedIsDom;

    internal static void ResetState()
    {
        _activeSetter = null;
        _searchedThisScene = false;
        _lockedIsDom = null;
        _shownManualToast = false;
    }

    internal static bool IsDomCard(CardSelection card)
    {
        return card != null && card.modRoller != null && card.modRoller.cardRarity > card.modRoller.rarityThresh;
    }

    [HarmonyPostfix]
    [HarmonyPatch("Awake")]
    private static void AwakePostfix(Samga3SongSetter __instance)
    {
        _activeSetter = __instance;
        _searchedThisScene = true;
        _lockedIsDom = null;
        _shownManualToast = false;
    }

    [HarmonyPostfix]
    [HarmonyPatch("AdjustDomLevel")]
    private static void AdjustDomLevelPostfix(Samga3SongSetter __instance, CardSelection selectScript)
    {
        _activeSetter = __instance;
        _searchedThisScene = true;
        if (__instance == null || !__instance.neutralScene || selectScript == null || selectScript.modRoller == null)
        {
            return;
        }

        if (!_lockedIsDom.HasValue)
        {
            bool pickedDom = IsDomCard(selectScript);
            _lockedIsDom = pickedDom;
            string routeLabel = pickedDom ? "支配路线 (Dom / ≥2星)" : "服从路线 (Sub / 1星)";
            ToolBoxPlugin.Log?.LogInfo($"[AutoSamga3] 首张道具已选择 ({selectScript.modRoller.curMod?.name})，后续3轮统一锁定: {routeLabel}");
            if (ToolBoxPlugin.AutoEnabled.Value && ToolBoxPlugin.AutoSamga3Route.Value)
            {
                ToolBoxPlugin.Gui?.ShowToast(
                    ToolBoxLoc.Get(pickedDom ? "toast_s3_locked_dom" : "toast_s3_locked_sub"),
                    2.5f);
            }
        }
    }

    internal static bool TryPickCard(
        List<CardSelection> readyCards,
        CardSelectMode cardMode,
        out CardSelection chosen,
        out bool waitForManualFirst,
        out string modeLabel)
    {
        chosen = null;
        waitForManualFirst = false;
        modeLabel = null;

        if (!ToolBoxPlugin.AutoEnabled.Value || !ToolBoxPlugin.AutoSamga3Route.Value || !IsSamga3RouteSceneActive || readyCards == null || readyCards.Count == 0)
        {
            return false;
        }

        Samga3RouteMode routeMode = ToolBoxPlugin.Samga3Route.Value;
        bool wantDom;

        switch (routeMode)
        {
            case Samga3RouteMode.Dom:
                wantDom = true;
                break;

            case Samga3RouteMode.Sub:
                wantDom = false;
                break;

            case Samga3RouteMode.ManualFirst:
                if (!_lockedIsDom.HasValue)
                {
                    waitForManualFirst = true;
                    if (!_shownManualToast)
                    {
                        _shownManualToast = true;
                        ToolBoxPlugin.Gui?.ShowToast(ToolBoxLoc.Get("toast_s3_manual"), 3.5f);
                        ToolBoxPlugin.Log?.LogInfo("[AutoSamga3] 手动选首张模式：等待玩家选择第 1 张道具以决定路线");
                    }
                    return true;
                }
                wantDom = _lockedIsDom.Value;
                break;

            default: // RandomLocked
                if (!_lockedIsDom.HasValue)
                {
                    bool hasDom = false;
                    bool hasSub = false;
                    for (int i = 0; i < readyCards.Count; i++)
                    {
                        if (IsDomCard(readyCards[i]))
                        {
                            hasDom = true;
                        }
                        else
                        {
                            hasSub = true;
                        }
                    }

                    if (hasDom && hasSub)
                    {
                        _lockedIsDom = UnityEngine.Random.Range(0, 2) == 0;
                    }
                    else
                    {
                        _lockedIsDom = hasDom;
                    }

                    ToolBoxPlugin.Log?.LogInfo(
                        $"[AutoSamga3] 首张随机锁定路线: {(_lockedIsDom.Value ? "支配路线 (Dom)" : "服从路线 (Sub)")}");
                }
                wantDom = _lockedIsDom.Value;
                break;
        }

        FilteredCards.Clear();
        for (int i = 0; i < readyCards.Count; i++)
        {
            CardSelection c = readyCards[i];
            if (IsDomCard(c) == wantDom)
            {
                FilteredCards.Add(c);
            }
        }

        string routeName = wantDom ? "支配" : "服从";
        if (FilteredCards.Count > 0)
        {
            chosen = cardMode == CardSelectMode.HighestMultiplier
                ? AutoCardSelectPatch.PickHighestMultiplier(FilteredCards)
                : FilteredCards[UnityEngine.Random.Range(0, FilteredCards.Count)];
            modeLabel = $"萨姆加3-{routeName}路线";
            return true;
        }

        // Rare fallback when all cards in Tier 2/3 rolled the opposite rarity: pick gracefully without stalling.
        chosen = cardMode == CardSelectMode.HighestMultiplier
            ? AutoCardSelectPatch.PickHighestMultiplier(readyCards)
            : readyCards[UnityEngine.Random.Range(0, readyCards.Count)];
        modeLabel = $"萨姆加3-{routeName}路线(本层无匹配卡回退)";
        return true;
    }
}
