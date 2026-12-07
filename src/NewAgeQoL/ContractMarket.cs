using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class ContractMarket
    {
        private const string ButtonName = "QoLContractMarket";

        private static readonly Dictionary<int, int> Goods = Build();

        private static Dictionary<int, int> Build()
        {
            var map = new Dictionary<int, int>();
            for (int i = 0; i < 12; i++) map[4100 + i] = 9024 + i;
            for (int i = 0; i < 6; i++) map[4112 + i] = 9055 + i;
            for (int i = 0; i < 3; i++) map[4118 + i] = 9093 + i;
            return map;
        }

        private static readonly Dictionary<int, int> Numbers = Reverse();

        private static Dictionary<int, int> Reverse()
        {
            var map = new Dictionary<int, int>();
            foreach (var pair in Goods) map[pair.Value] = 701 + pair.Key - 4100;
            return map;
        }

        internal static int Good(int contract) => Goods.TryGetValue(contract, out int thing) ? thing : 0;

        internal static int Number(int thing) => Numbers.TryGetValue(thing, out int number) ? number : 0;

        private static readonly AccessTools.FieldRef<AbstractShopItemRenderer<IThingTradeItem>, Text> Line1 =
            AccessTools.FieldRefAccess<AbstractShopItemRenderer<IThingTradeItem>, Text>("DescriptionText1");
        private static readonly AccessTools.FieldRef<AbstractShopItemRenderer<IThingTradeItem>, Text> Line2 =
            AccessTools.FieldRefAccess<AbstractShopItemRenderer<IThingTradeItem>, Text>("DescriptionText2");
        private static readonly AccessTools.FieldRef<AbstractShopItemRenderer<IThingTradeItem>, Text> Line3 =
            AccessTools.FieldRefAccess<AbstractShopItemRenderer<IThingTradeItem>, Text>("DescriptionText3");

        private static readonly Color Ink = new Color32(0x7A, 0x3E, 0x12, 0xFF);

        internal static void Card(ShopThingItemRenderer r, IThingTradeItem item)
        {
            if (r == null) return;
            try
            {
                int number = item != null && item.ThingInfo != null ? Number(item.ThingInfo.ThingId) : 0;
                if (number == 0) return;
                var lines = new[] { Line1(r), Line2(r), Line3(r) };
                string text = Lang.F("{0} контракт", number);
                foreach (var line in lines)
                {
                    if (line == null || line.gameObject.activeSelf) continue;
                    line.text = text;
                    line.color = Ink;
                    line.fontStyle = FontStyle.Bold;
                    line.gameObject.SetActive(true);
                    return;
                }
                var last = lines[2] ?? lines[1] ?? lines[0];
                if (last != null) last.text = last.text + " · " + text;
            }
            catch (Exception e) { Plugin.Fault("[contract market] fetish card: " + e.Message); }
        }

        internal static void Sync(InventoryThingItemRenderer r)
        {
            if (r == null) return;
            try
            {
                var d = r.Data;
                int thing = d != null && d.InventoryId > 0 ? Good(d.ThingId) : 0;
                var button = r.transform.Find(ButtonName);
                if (button == null)
                {
                    if (thing == 0) return;
                    button = Make(r);
                    if (button == null) return;
                }
                var tag = button.GetComponent<ContractMarketTag>();
                if (tag != null) tag.Thing = thing;
                if (thing != 0) Tint(button, MarketLook.Here);
                if (thing != 0 && button.GetSiblingIndex() != button.parent.childCount - 1) button.SetAsLastSibling();
                if (button.gameObject.activeSelf != (thing != 0)) button.gameObject.SetActive(thing != 0);
            }
            catch (Exception e) { Plugin.Fault("[contract market] cell: " + e.Message); }
        }

        private static void Tint(Transform button, bool here)
        {
            var ring = button.GetComponent<Image>();
            if (ring != null) ring.color = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, here ? 1f : 0.7f);
            var fill = button.Find("fill")?.GetComponent<Image>();
            if (fill != null) fill.color = new Color(0.16f, 0.11f, 0.06f, 0.92f);
            var bag = button.Find("bag")?.GetComponent<Image>();
            if (bag != null) bag.color = here ? WardrobeLook.Accent : new Color(0.86f, 0.80f, 0.66f, 1f);
        }

        private static Transform Make(InventoryThingItemRenderer r)
        {
            var cell = r.transform as RectTransform;
            if (cell == null) return null;
            float h = cell.rect.height > 1f ? cell.rect.height : 70f;
            float side = Mathf.Clamp(h * 0.34f, 20f, 36f);
            float inset = Mathf.Clamp(h * 0.12f, 6f, 13f);
            int radius = Mathf.Clamp(Mathf.RoundToInt(side * 0.3f), 4, 8);

            var go = new GameObject(ButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = cell.gameObject.layer;
            go.transform.SetParent(cell, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(inset, -inset);
            rt.sizeDelta = new Vector2(side, side);
            rt.localScale = Vector3.one;

            var ring = go.GetComponent<Image>();
            ring.sprite = OnlineWindow.RoundedExact(radius);
            ring.type = Image.Type.Sliced;
            ring.color = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, 0.75f);

            var fillGo = new GameObject("fill", typeof(RectTransform), typeof(Image));
            fillGo.layer = go.layer;
            fillGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)fillGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var fill = fillGo.GetComponent<Image>();
            fill.sprite = OnlineWindow.RoundedExact(Mathf.Max(3, radius - 1));
            fill.type = Image.Type.Sliced;
            fill.color = new Color(0.16f, 0.11f, 0.06f, 0.88f);
            fill.raycastTarget = false;

            var bagGo = new GameObject("bag", typeof(RectTransform), typeof(Image));
            bagGo.layer = go.layer;
            bagGo.transform.SetParent(go.transform, false);
            float pad = Mathf.Max(3f, side * 0.17f);
            OnlineWindow.Place((RectTransform)bagGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(pad, pad), new Vector2(-pad, -pad));
            var bag = bagGo.GetComponent<Image>();
            bag.sprite = Icons.Bag();
            bag.preserveAspect = true;
            bag.raycastTarget = false;
            bag.color = WardrobeLook.Accent;

            var tag = go.AddComponent<ContractMarketTag>();
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                int thing = tag.Thing;
                if (thing > 0) MarketLook.Show(thing, Lang.Game(RecipeData.ThingName(thing)), false);
            });
            return rt;
        }
    }

    [HarmonyPatch(typeof(ShopThingItemRenderer), "UpdateView")]
    public static class ContractFetishCardPatch
    {
        private static void Postfix(ShopThingItemRenderer __instance, IThingTradeItem thingTradeItem) => ContractMarket.Card(__instance, thingTradeItem);
    }

    internal sealed class ContractMarketTag : MonoBehaviour
    {
        internal int Thing;
    }
}
