using System;
using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    internal class ShopLift : MonoBehaviour
    {
        internal static int Open;

        private void OnEnable() { Open++; Lift(); }
        private void OnDisable() { Open = Mathf.Max(0, Open - 1); }
        private void LateUpdate() => Lift();

        private void Lift()
        {
            var content = transform.Find("ContentWrapper") as RectTransform;
            if (content == null) return;
            var canvas = GetComponentInParent<Canvas>();
            float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 0f;
            if (scale <= 0) scale = Mathf.Max(0.01f, Screen.height / 1080f);
            float lift = ChatDock.CoverPixels / scale;
            if (lift > 0) lift += 6;
            if (Mathf.Abs(content.offsetMin.y - lift) > 0.5f) content.offsetMin = new Vector2(content.offsetMin.x, lift);
        }

        private static bool _hadWindow;

        internal static void Tick()
        {
            try
            {
                bool has = Open > 0;
                if (has != _hadWindow)
                {
                    _hadWindow = has;
                    foreach (var h in UnityEngine.Object.FindObjectsOfType<HintHolder>())
                        try { h.OnPointerExit(null); } catch { }
                }
            }
            catch (Exception e) { Journal.Caught("[shop] above chat: " + e.Message); }
        }

        internal static void Attach(BasePanelContentWindow w)
        {
            try { if (w != null && w.GetComponent<ShopLift>() == null) w.gameObject.AddComponent<ShopLift>(); }
            catch (Exception e) { Journal.Caught("[shop] lift: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(MagicShopController), "BuildWindow")]
    internal static class ShopLiftMagicPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(ShopController), "BuildWindow")]
    internal static class ShopLiftShopPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(MarketBuyThingController), "BuildWindow")]
    internal static class ShopLiftMarketPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(ClanTreasuryListThingsController), "BuildWindow")]
    internal static class ShopLiftClanTreasuryListThingsPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(ClanTreasuryPutThingController), "BuildWindow")]
    internal static class ShopLiftClanTreasuryPutThingPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(ClanTreasuryPutCrystallsController), "BuildWindow")]
    internal static class ShopLiftClanTreasuryPutCrystallsPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(StorageGetThingController), "BuildWindow")]
    internal static class ShopLiftStorageGetThingPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(StoragePutThingController), "BuildWindow")]
    internal static class ShopLiftStoragePutThingPatch
    {
        private static void Postfix(BasePanelContentWindow __result) => ShopLift.Attach(__result);
    }

    [HarmonyPatch(typeof(HintHolder), nameof(HintHolder.Update))]
    internal static class ShopLiftHintGuard
    {

        private static bool Prefix(HintHolder __instance)
        {
            if (ShopLift.Open <= 0) return true;
            if (__instance._mouseEnterTime <= 0f) return true;
            if (__instance.GetComponentInParent<TradePanelContentWindow>() != null) return true;
            __instance._mouseEnterTime = 0f;
            return false;
        }
    }
}
