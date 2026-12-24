using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

internal static class ModBanManager
{
    internal static readonly string[] RedMods = { "Doom" };
    internal static readonly string[] GoldMods = { "Double", "Fission", "Gravity", "Ghost", "Hold" };
    internal static readonly string[] SilverMods = { "TempoUp", "Mini", "Mine", "Nitros", "Whip" };
    internal static readonly string[] WhiteMods =
    {
        "YinAndYang", "Ritual", "Perception", "Barrier", "Sap", "Needle",
        "Glass", "Guardian", "Retribution", "Stamina", "Seer", "Blast"
    };

    internal static readonly string[] AllBannableMods = BuildAllList();

    private static readonly HashSet<string> BannedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private static string _syncedRaw;

    private static string[] BuildAllList()
    {
        List<string> all = new List<string>(24);
        all.AddRange(RedMods);
        all.AddRange(GoldMods);
        all.AddRange(SilverMods);
        all.AddRange(WhiteMods);
        return all.ToArray();
    }

    internal static int BannedCount
    {
        get
        {
            EnsureSynced();
            return BannedSet.Count;
        }
    }

    internal static bool IsBanned(string modName)
    {
        if (string.IsNullOrEmpty(modName))
        {
            return false;
        }

        EnsureSynced();
        return BannedSet.Contains(modName);
    }

    internal static void ToggleBan(string modName)
    {
        if (string.IsNullOrEmpty(modName))
        {
            return;
        }

        EnsureSynced();
        bool nowBanned;
        if (BannedSet.Contains(modName))
        {
            BannedSet.Remove(modName);
            nowBanned = false;
        }
        else
        {
            BannedSet.Add(modName);
            nowBanned = true;
        }

        SaveToConfig();
        if (nowBanned)
        {
            RerollVisibleBannedCards();
        }
    }

    internal static void SetGroupBanned(string[] group, bool banned)
    {
        if (group == null || group.Length == 0)
        {
            return;
        }

        EnsureSynced();
        for (int i = 0; i < group.Length; i++)
        {
            if (banned)
            {
                BannedSet.Add(group[i]);
            }
            else
            {
                BannedSet.Remove(group[i]);
            }
        }

        SaveToConfig();
        if (banned)
        {
            RerollVisibleBannedCards();
        }
    }

    internal static void ClearAll()
    {
        EnsureSynced();
        if (BannedSet.Count == 0)
        {
            return;
        }

        BannedSet.Clear();
        SaveToConfig();
    }

    internal static void EnsureSynced()
    {
        string raw = ToolBoxPlugin.BannedModifiers != null ? (ToolBoxPlugin.BannedModifiers.Value ?? string.Empty) : string.Empty;
        if (string.Equals(raw, _syncedRaw, StringComparison.Ordinal))
        {
            return;
        }

        _syncedRaw = raw;
        BannedSet.Clear();

        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        string[] parts = raw.Split(new[] { ',', ';', '|', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < parts.Length; i++)
        {
            string trimmed = parts[i].Trim();
            if (!string.IsNullOrEmpty(trimmed))
            {
                BannedSet.Add(trimmed);
            }
        }
    }

    private static void SaveToConfig()
    {
        List<string> ordered = new List<string>(BannedSet.Count);
        for (int i = 0; i < AllBannableMods.Length; i++)
        {
            if (BannedSet.Contains(AllBannableMods[i]))
            {
                ordered.Add(AllBannableMods[i]);
            }
        }

        string joined = string.Join(",", ordered);
        _syncedRaw = joined;
        if (ToolBoxPlugin.BannedModifiers != null)
        {
            ToolBoxPlugin.BannedModifiers.Value = joined;
        }
    }

    internal static void RerollVisibleBannedCards()
    {
        CardSelection[] cards = UnityEngine.Object.FindObjectsOfType<CardSelection>();
        if (cards == null)
        {
            return;
        }

        for (int i = 0; i < cards.Length; i++)
        {
            CardSelection card = cards[i];
            if (card == null || !card.gameObject.activeInHierarchy || !card.faceUp ||
                card.modRoller == null || card.modRoller.curMod == null)
            {
                continue;
            }

            if (IsBanned(card.modRoller.curMod.name))
            {
                card.modRoller.RollMod();
            }
        }
    }
}

[HarmonyPatch(typeof(ModRoll), "RollMod")]
internal static class ModBanRollPatch
{
    private const int TierWhite = 0;
    private const int TierSilver = 1;
    private const int TierGold = 2;
    private const int TierRed = 3;

    private static readonly List<int> CandidateIndices = new List<int>(16);
    private static readonly HashSet<string> PartnerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static void Postfix(ModRoll __instance, ref Sprite ___modImage)
    {
        if (__instance == null || __instance.curMod == null || ModBanManager.BannedCount == 0)
        {
            return;
        }

        // Only filter card-selection rollers (leave internal GameManager.oneModRoll / Ritual / Hex intact).
        CardSelection ownerCard = __instance.GetComponentInParent<CardSelection>();
        if (ownerCard == null && __instance.GetComponentInParent<CardAnimation>() == null)
        {
            return;
        }

        if (!ModBanManager.IsBanned(__instance.curMod.name))
        {
            return;
        }

        if (ownerCard != null)
        {
            CollectPartnerNames(ownerCard);
        }
        else
        {
            PartnerNames.Clear();
        }

        int originalTier = ResolveRolledTier(__instance);
        bool whiteOnly = GameManager.instance != null && GameManager.instance.whiteAndDown;
        bool redAllowed = !whiteOnly && (GameManager.instance == null || !GameManager.instance.redSelected);

        int[] tierOrder = BuildTierOrder(originalTier, whiteOnly, redAllowed);

        // Pass 1: try to pick an unbanned modifier that also avoids duplicating partner cards on the same tier.
        if (TryPickFromTiers(__instance, ref ___modImage, originalTier, tierOrder, avoidPartners: true))
        {
            return;
        }

        // Pass 2: allow partner duplicates if too few unbanned cards exist in the pool.
        TryPickFromTiers(__instance, ref ___modImage, originalTier, tierOrder, avoidPartners: false);
    }

    private static bool TryPickFromTiers(ModRoll roller, ref Sprite modImage, int originalTier, int[] tierOrder, bool avoidPartners)
    {
        for (int t = 0; t < tierOrder.Length; t++)
        {
            int tier = tierOrder[t];
            List<GameObject> pool = GetPool(roller, tier);
            if (pool == null || pool.Count == 0)
            {
                continue;
            }

            CandidateIndices.Clear();
            for (int i = 0; i < pool.Count; i++)
            {
                GameObject prefab = pool[i];
                if (prefab == null || ModBanManager.IsBanned(prefab.name))
                {
                    continue;
                }

                if (tier == TierGold && IsGoldAlreadyActive(prefab.name))
                {
                    continue;
                }

                if (avoidPartners && PartnerNames.Contains(prefab.name))
                {
                    continue;
                }

                CandidateIndices.Add(i);
            }

            if (CandidateIndices.Count == 0)
            {
                continue;
            }

            int chosenIdx = CandidateIndices[UnityEngine.Random.Range(0, CandidateIndices.Count)];
            ApplyReplacement(roller, ref modImage, originalTier, tier, pool[chosenIdx], chosenIdx);
            return true;
        }

        return false;
    }

    private static void ApplyReplacement(ModRoll roller, ref Sprite modImage, int originalTier, int tier, GameObject chosen, int indexInPool)
    {
        roller.curMod = chosen;
        Image prefabImg = chosen.GetComponent<Image>();
        if (prefabImg != null)
        {
            modImage = prefabImg.sprite;
        }

        Image parentImg = roller.transform.parent != null ? roller.transform.parent.GetComponent<Image>() : null;
        bool changedTier = tier != originalTier;

        switch (tier)
        {
            case TierWhite:
                if (changedTier)
                {
                    roller.cardRarity = Mathf.Min(0, roller.rarityThresh);
                }
                ApplyCardVisuals(roller, parentImg, Color.white, "*", string.Empty);
                break;

            case TierSilver:
                if (changedTier)
                {
                    roller.cardRarity = Mathf.Clamp(roller.rarityThresh + 1, roller.rarityThresh + 1, roller.goldThresh);
                }
                ApplyCardVisuals(roller, parentImg, Color.grey, "**", "x1.2");
                break;

            case TierGold:
                roller.roll = indexInPool;
                if (changedTier)
                {
                    roller.cardRarity = Mathf.Clamp(roller.goldThresh + 1, roller.goldThresh + 1, Mathf.Max(roller.goldThresh + 1, roller.redThresh - 1));
                }
                ApplyCardVisuals(roller, parentImg, Color.yellow, "***", "x1.5");
                break;

            case TierRed:
                if (changedTier)
                {
                    roller.cardRarity = Mathf.Max(11, roller.redThresh);
                }
                ApplyCardVisuals(roller, parentImg, Color.red, "****", "x2");
                break;
        }
    }

    private static void ApplyCardVisuals(ModRoll roller, Image parentImg, Color color, string stars, string multText)
    {
        if (parentImg != null)
        {
            parentImg.color = color;
        }

        if (roller.theStars != null)
        {
            roller.theStars.text = stars;
            roller.theStars.color = color;
        }

        if (roller.multipierText != null)
        {
            roller.multipierText.text = multText;
            roller.multipierText.color = color;
        }
    }

    private static int ResolveRolledTier(ModRoll roller)
    {
        if (roller.cardRarity <= roller.rarityThresh) return TierWhite;
        if (roller.cardRarity <= roller.goldThresh) return TierSilver;
        if (roller.cardRarity <= 10) return TierGold;
        return TierRed;
    }

    private static int[] BuildTierOrder(int originalTier, bool whiteOnly, bool redAllowed)
    {
        if (whiteOnly)
        {
            return new[] { TierWhite };
        }

        return originalTier switch
        {
            TierRed => redAllowed ? new[] { TierRed, TierGold, TierSilver, TierWhite } : new[] { TierGold, TierSilver, TierWhite },
            TierGold => redAllowed ? new[] { TierGold, TierSilver, TierWhite, TierRed } : new[] { TierGold, TierSilver, TierWhite },
            TierSilver => redAllowed ? new[] { TierSilver, TierGold, TierWhite, TierRed } : new[] { TierSilver, TierGold, TierWhite },
            _ => redAllowed ? new[] { TierWhite, TierSilver, TierGold, TierRed } : new[] { TierWhite, TierSilver, TierGold }
        };
    }

    private static List<GameObject> GetPool(ModRoll roller, int tier)
    {
        return tier switch
        {
            TierWhite => roller.theMod,
            TierSilver => roller.silverMod,
            TierGold => roller.goldMod,
            TierRed => roller.redMod,
            _ => null
        };
    }

    private static bool IsGoldAlreadyActive(string modName)
    {
        GameManager gm = GameManager.instance;
        if (gm == null || gm.activeGoldMods == null)
        {
            return false;
        }

        for (int i = 0; i < gm.activeGoldMods.Count; i++)
        {
            if (gm.activeGoldMods[i] == modName)
            {
                return true;
            }
        }

        return false;
    }

    private static void CollectPartnerNames(CardSelection ownerCard)
    {
        PartnerNames.Clear();
        if (ownerCard.partnerCards == null)
        {
            return;
        }

        for (int i = 0; i < ownerCard.partnerCards.Length; i++)
        {
            GameObject partnerGo = ownerCard.partnerCards[i];
            if (partnerGo == null)
            {
                continue;
            }

            CardSelection partner = partnerGo.GetComponent<CardSelection>();
            if (partner != null && partner.modRoller != null && partner.modRoller.curMod != null)
            {
                PartnerNames.Add(partner.modRoller.curMod.name);
            }
        }
    }
}

/// <summary>
/// Prevents infinite reroll thrashing in CardSelection.CheckPartnerCards() if the user banned
/// so many modifiers that fewer than (partnerCards.Length + 1) distinct unbanned cards remain.
/// </summary>
[HarmonyPatch(typeof(CardSelection), "CheckPartnerCards")]
internal static class ModBanPartnerGuardPatch
{
    private static readonly HashSet<string> DistinctAvailable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static bool Prefix(CardSelection __instance)
    {
        if (ModBanManager.BannedCount == 0 || __instance == null || __instance.modRoller == null || __instance.partnerCards == null)
        {
            return true;
        }

        int needed = __instance.partnerCards.Length + 1;
        ModRoll roller = __instance.modRoller;
        bool whiteOnly = GameManager.instance != null && GameManager.instance.whiteAndDown;

        DistinctAvailable.Clear();
        AddUnbanned(roller.theMod);
        if (!whiteOnly)
        {
            AddUnbanned(roller.silverMod);
            AddUnbanned(roller.goldMod);
            if (GameManager.instance == null || !GameManager.instance.redSelected)
            {
                AddUnbanned(roller.redMod);
            }
        }

        return DistinctAvailable.Count >= needed;
    }

    private static void AddUnbanned(List<GameObject> list)
    {
        if (list == null)
        {
            return;
        }

        for (int i = 0; i < list.Count; i++)
        {
            GameObject go = list[i];
            if (go != null && !ModBanManager.IsBanned(go.name))
            {
                DistinctAvailable.Add(go.name);
            }
        }
    }
}

/// <summary>
/// Also filters banned modifiers out of Gauntlet's between-stage gold modifier picker
/// (GauntletGoldRoller) whenever enough unbanned choices remain.
/// </summary>
[HarmonyPatch(typeof(GauntletGoldRoller), "Start")]
internal static class ModBanGauntletGoldPatch
{
    private static void Prefix(GauntletGoldRoller __instance)
    {
        if (ModBanManager.BannedCount == 0 || __instance == null ||
            __instance.theMods == null || __instance.modImages == null)
        {
            return;
        }

        int minKeep = __instance.AllRollers != null ? Mathf.Max(1, __instance.AllRollers.Count) : 1;
        int unbannedCount = 0;
        for (int i = 0; i < __instance.theMods.Count; i++)
        {
            if (!ModBanManager.IsBanned(__instance.theMods[i]))
            {
                unbannedCount++;
            }
        }

        if (unbannedCount < minKeep)
        {
            return;
        }

        for (int i = __instance.theMods.Count - 1; i >= 0; i--)
        {
            if (ModBanManager.IsBanned(__instance.theMods[i]))
            {
                __instance.theMods.RemoveAt(i);
                if (i < __instance.modImages.Count)
                {
                    __instance.modImages.RemoveAt(i);
                }
            }
        }
    }
}
