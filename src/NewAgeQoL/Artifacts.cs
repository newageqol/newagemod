using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Shop;
using Transport.Messages.Responses.Things.Thingtabs;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;
using HarmonyLib;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(LocationMapBuilder), "Build")]
    public static class ArtifactsMapPatch
    {
        private static void Postfix(LocationMap __result)
        {
            if (__result != null) Artifacts.LastMap = __result;
        }
    }

    internal static partial class Artifacts
    {
        private const int IlleniumLoc = 2, BankLoc = 21;
        private const int WinInventory = -104, WinBox = -100, WinByLocation = -105;
        private const int BtnDress = 1, BtnDressExtra = 2, BtnTakeOff = 4, BtnGetFromBox = 0x4000, BtnPutToBox = 0x8000, BtnCraft = 0x80;

        internal static bool Busy;
        internal static bool Internal;
        internal static string Status = "";
        internal static float StatusAt;

        private struct Item
        {
            internal int Inv, Tab, ThingId, Qty, Rarity;
            internal string Name;
        }

        private static readonly List<Item> Scanned = new List<Item>();
        private static readonly List<InventoryWearResponseMessageItem> Worn = new List<InventoryWearResponseMessageItem>();
        private static readonly Dictionary<int, (bool Ok, string Err)> Ctx = new Dictionary<int, (bool, string)>();
        private static readonly HashSet<int> GotTabs = new HashSet<int>();
        private static List<int> _tabs;
        private static int _tabsWindow = int.MinValue;
        private static int _tabsAltWindow = int.MinValue;
        private static bool _gotWear;
        private static bool _lastOk;
        private static bool _exact;
        private static string _lastErr = "";
        private static bool _put;
        private static bool _scanOk;
        private static bool _listeners;

        private static string Saved
        {
            get { return Plugin.CfgStash != null ? Plugin.CfgStash.Value ?? "" : ""; }
            set { if (Plugin.CfgStash != null) Plugin.CfgStash.Value = value ?? ""; }
        }

        internal static bool HasStash => !string.IsNullOrEmpty(Saved.Trim());

        private static readonly Dictionary<int, InventoryWearResponseMessageItem> Slots = new Dictionary<int, InventoryWearResponseMessageItem>();
        private static bool _slotsFresh;

        internal static Dictionary<int, InventoryWearResponseMessageItem> WornSlots()
        {
            if (_slotsFresh) return Slots;
            _slotsFresh = true;
            Slots.Clear();
            foreach (var w in Worn)
                if (w != null && w.SlotId > 0 && !Slots.ContainsKey(w.SlotId)) Slots[w.SlotId] = w;
            return Slots;
        }

        internal static Dictionary<int, int> WornMap()
        {
            var map = new Dictionary<int, int>();
            foreach (var w in Worn)
                if (w != null && w.ThingId > 0 && !map.ContainsKey(w.ThingId)) map[w.ThingId] = w.SlotId;
            return map;
        }

        private static void Forget() => Saved = "";

        internal static int Pending => Recall().Count;

        internal static void ForgetStash()
        {
            Forget();
            ManikinOn = false;
            KeepTaken(new Dictionary<int, int>());
            KeepSpare(new Dictionary<int, int>());
            Say(Lang.T("список возврата очищен"));
        }

        internal static void Stash()
        {
            if (Busy || Plugin.Instance == null) return;
            if (SideButtons.InCombat()) { Plugin.Trace("[art] no storage trips from combat"); return; }
            if (SideButtons.ClaimLocked()) { Plugin.Trace("[art] no storage trips from a fight claim"); return; }
            if (Manikin.Filled().Count == 0)
            {
                Plugin.Trace("[art] spare kit is empty, nothing to change into");
                Notice.Show(Lang.T("Запасной набор пуст — выбери в нём вещи, тогда кнопка переоденет."), 5f);
                Manikin.Toggle();
                return;
            }
            Plugin.Instance.StartCoroutine(StashRoutine());
        }

        internal static void Restore()
        {
            if (Busy || Plugin.Instance == null) return;
            if (SideButtons.InCombat()) { Plugin.Trace("[art] no storage trips from combat"); return; }
            if (SideButtons.ClaimLocked()) { Plugin.Trace("[art] no storage trips from a fight claim"); return; }
            Plugin.Instance.StartCoroutine(RestoreRoutine());
        }

        internal static void Switch(int kit)
        {
            if (Busy || Plugin.Instance == null || !HasStash) return;
            if (SideButtons.InCombat()) { Plugin.Trace("[art] no storage trips from combat"); return; }
            if (SideButtons.ClaimLocked()) { Plugin.Trace("[art] no storage trips from a fight claim"); return; }
            Plugin.Instance.StartCoroutine(SwitchRoutine(kit));
        }

        internal static bool KitOn => ManikinOn;

        internal static Dictionary<int, int> MainSet()
        {
            var map = new Dictionary<int, int>();
            foreach (var m in Recall())
                if (m.SlotId > 0 && m.ThingId > 0 && !map.ContainsKey(m.SlotId)) map[m.SlotId] = m.ThingId;
            return map;
        }

        internal static LocationMap LastMap;

        private static void EnsureListeners()
        {
            if (_listeners) return;
            var nc = NetworkConnection.Instance;
            if (nc == null) return;
            nc.AddMessageListener(ResponseConsts.THING_TYPE_TABS_RESPONSE, OnTabs);
            nc.AddMessageListener(ResponseConsts.THING_TAB_INVENTORY_RESPONSE, OnBagTab);
            nc.AddMessageListener(ResponseConsts.BOX_TAB_RESPONSE, OnShopTab);
            nc.AddMessageListener(ResponseConsts.INVENTORY_WEAR_RESPONSE, OnWear);
            nc.AddMessageListener(ResponseConsts.THING_CONTEXT_ACTION_RESPONSE, OnAction);
            _listeners = true;
        }

        private static void OnTabs(object m)
        {
            if (m is ThingTypeTabsResponseMessage t && t.TabIds != null && (t.WindowId == _tabsWindow || t.WindowId == _tabsAltWindow))
                _tabs = t.TabIds.Distinct().ToList();
        }

        private static void OnBagTab(object m)
        {
            if (!(m is ThingTabInventoryResponseMessage inv) || inv.WindowId != _tabsWindow && inv.WindowId != _tabsAltWindow) return;
            GotTabs.Add(inv.TabNumber);
            if (inv.Things == null) return;
            foreach (var th in inv.Things)
            {
                if (th.Inventories == null) continue;
                foreach (var ii in th.Inventories)
                {
                    Add(new Item { Inv = ii.InventoryId, Tab = inv.TabNumber, ThingId = th.ThingId, Qty = ii.Quantity, Rarity = th.Rarity, Name = th.Name ?? "" });
                    Flasks.NoteUse(th.ThingId, ii.CanUse ?? 0);
                    Flasks.Note(th.ThingId, th.Image, th.SubType, th.Rarity, th.Level);
                }
            }
        }

        private static void OnShopTab(object m)
        {
            if (!(m is ShopTabContentResponseMessage shop) || shop.WindowId != _tabsWindow && shop.WindowId != _tabsAltWindow) return;
            int tab = shop.TabId.GetValueOrDefault();
            GotTabs.Add(tab);
            if (shop.Items == null) return;
            foreach (var it in shop.Items)
            {
                if (it == null || it.ThingInfo == null) continue;
                Add(new Item
                {
                    Inv = it.ShopItemId.GetValueOrDefault(),
                    Tab = tab,
                    ThingId = it.ThingInfo.ThingId,
                    Qty = it.Quantity.GetValueOrDefault(1),
                    Rarity = it.ThingInfo.Rarity,
                    Name = it.ThingInfo.Name ?? "",
                });
                Flasks.NoteUse(it.ThingInfo.ThingId, it.CanUse);
                Flasks.Note(it.ThingInfo.ThingId, it.ThingInfo.Image, it.ThingInfo.SubType,
                            it.ThingInfo.Rarity, it.ThingInfo.Level.GetValueOrDefault());
            }
        }

        private static void Add(Item item)
        {
            if (item.Inv == 0 || item.Qty <= 0) return;
            foreach (var s in Scanned) if (s.Inv == item.Inv) return;
            Scanned.Add(item);
        }

        private static void OnWear(object m)
        {
            if (!(m is InventoryWearResponseMessage w)) return;
            int me = Me();
            if (w.UserId != 0 && me != 0 && w.UserId != me) return;
            Worn.Clear();
            if (w.Items != null) Worn.AddRange(w.Items);
            _slotsFresh = false;
            _gotWear = true;
        }

        private static void OnAction(object m)
        {
            if (m is ThingContextActionResponseMessage r)
                lock (Ctx) Ctx[r.Id] = (r.Success, r.ErrorMessage);
        }

        private struct Slot
        {
            internal int ThingId, SlotId;
        }

        private static void Remember(List<Slot> slots)
        {
            var parts = slots.Select(x => x.ThingId + ";" + x.SlotId).ToArray();
            Saved = string.Join(",", parts);
            Plugin.Trace("[art] remembered " + parts.Length + ": " + Saved);
        }

        private static List<Slot> Recall()
        {
            var list = new List<Slot>();
            foreach (var pair in Saved.Split(','))
            {
                var parts = pair.Split(';');
                if (parts.Length < 2) continue;
                if (!int.TryParse(parts[0].Trim(), out int id) || !int.TryParse(parts[1].Trim(), out int slot)) continue;
                list.Add(new Slot { ThingId = id, SlotId = slot });
            }
            return list;
        }

        private static bool ExtraSlot(int slot) => slot >= 19 && slot <= 24;

        private static bool Guarded(int rarity) => rarity == WardrobeArt.Rarity || rarity == (int)EThingRarity.MYTHICAL;

        private static void Send(BaseRequest request)
        {
            Internal = true;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc != null && nc.IsConnected()) nc.SendRequest(request);
            }
            catch (System.Exception e) { Plugin.Fault("[art] " + e.Message); }
            finally { Internal = false; }
        }

        private static IEnumerator Wait(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
        }

        private static int Me()
        {
            try
            {
                var info = Controllers.User?.UserInfo;
                return info != null ? info.UserId : 0;
            }
            catch { return 0; }
        }

        private static int Loc()
        {
            try
            {
                var ud = Controllers.User;
                return ud != null ? ud.CurrentLocationId : -1;
            }
            catch { return -1; }
        }

        private static void Say(string text)
        {
            Status = text;
            StatusAt = Time.unscaledTime;
            Plugin.Trace("[art] " + text + " (loc=" + Loc() + ")");
            try { AirMessageScript.ShowInformationNotification(Lang.F("Вещи: {0}", text)); } catch { }
        }

        internal static void Step(string text)
        {
            Status = text;
            StatusAt = Time.unscaledTime;
        }
    }
}
