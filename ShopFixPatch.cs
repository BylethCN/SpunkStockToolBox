using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SpunkStockToolBox;

/// <summary>
/// Fixes a vanilla localization race condition in ShopButton / InitDrink:
/// When an already-purchased item activates notEnoughText in Start()/SetPurchased(),
/// the LocalizeStringEvent on notEnoughText asynchronously overwrites the text back to
/// "Not Enough" ("不足够") on the next frame, even though cost is 0 and text color is gray.
/// </summary>
[HarmonyPatch(typeof(ShopButton), "OnEnable")]
internal static class ShopButtonOnEnableFixPatch
{
    private static void Postfix(ShopButton __instance)
    {
        ShopFixHelper.SyncPurchasedVisual(__instance);
    }
}

[HarmonyPatch(typeof(ShopButton), "Update")]
internal static class ShopButtonUpdateFixPatch
{
    private static void Postfix(ShopButton __instance)
    {
        ShopFixHelper.SyncPurchasedVisual(__instance);
    }
}

[HarmonyPatch(typeof(InitDrink), "Update")]
internal static class InitDrinkUpdateFixPatch
{
    private static void Postfix(InitDrink __instance, ShopButton ___theButtonInfo, Button ___theButton)
    {
        if (!ToolBoxPlugin.FixShopDisplay.Value || __instance == null || ___theButtonInfo == null || ___theButton == null)
        {
            return;
        }

        if (___theButton.interactable || ___theButtonInfo.cost != 0)
        {
            return;
        }

        Text statusText = ___theButtonInfo.notEnoughText;
        if (statusText == null || string.IsNullOrEmpty(__instance.purchasedText))
        {
            return;
        }

        if (statusText.text != __instance.purchasedText)
        {
            statusText.text = __instance.purchasedText;
        }

        if (statusText.color != Color.gray)
        {
            statusText.color = Color.gray;
        }

        if (!statusText.gameObject.activeSelf)
        {
            statusText.gameObject.SetActive(true);
        }
    }
}

internal static class ShopFixHelper
{
    internal static void SyncPurchasedVisual(ShopButton button)
    {
        if (!ToolBoxPlugin.FixShopDisplay.Value || button == null || !button.oneTimePurchase)
        {
            return;
        }

        if (PlayerPrefs.GetInt(button.gameObject.name, 0) <= 0)
        {
            return;
        }

        if (button.cost != 0)
        {
            button.cost = 0;
        }

        if (button.costText != null && button.costText.text != "0")
        {
            button.costText.text = "0";
        }

        Text statusText = button.notEnoughText;
        if (statusText == null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(button.purchasedString) && statusText.text != button.purchasedString)
        {
            statusText.text = button.purchasedString;
        }

        if (statusText.color != Color.gray)
        {
            statusText.color = Color.gray;
        }

        if (!statusText.gameObject.activeSelf)
        {
            statusText.gameObject.SetActive(true);
        }
    }
}
