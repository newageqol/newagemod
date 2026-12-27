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
    internal static partial class Artifacts
    {
        private static IEnumerator EnsureStorage()
        {
            if (AtStorage()) yield break;
            if (GameState.InCombat()) { Journal.Trace("[art] storage trip stopped: in combat"); yield break; }

            if (GameState.Location() != IlleniumLoc && GameState.Location() != BankLoc)
            {
                Say(Lang.T("возвращаюсь в город"));
                Send(new ReturnToIlleniumRequest(true));
                float t = 0f;
                while (t < 60f && GameState.Location() != IlleniumLoc) { yield return null; t += Time.unscaledDeltaTime; }
                yield return Wait(0.6f);
            }

            if (GameState.Location() == IlleniumLoc)
            {
                Say(Lang.T("иду в банк"));
                Send(new ChangeMapRequest(BankLoc));
                float t = 0f;
                while (t < 60f && GameState.Location() != BankLoc) { yield return null; t += Time.unscaledDeltaTime; }
                yield return Wait(0.6f);
            }

            if (GameState.Location() == BankLoc)
            {
                int door = StorageDoor();
                if (door <= 0) { Say(Lang.T("в банке не нашёл дверь хранилища")); yield break; }
                Say(Lang.T("иду в хранилище"));
                Send(new ChangeMapRequest(door));
                float t = 0f;
                while (t < 60f && GameState.Location() != door) { yield return null; t += Time.unscaledDeltaTime; }
                yield return Wait(0.6f);
            }
        }

        private static void KeepStorage()
        {
            var seen = new Dictionary<int, int>();
            foreach (var it in Scanned)
            {
                if (it.ThingId <= 0 || it.Qty <= 0) continue;
                int had;
                seen.TryGetValue(it.ThingId, out had);
                seen[it.ThingId] = had + it.Qty;
            }
            Storage.Remember(seen);
            Journal.Trace("[art] storage remembered, item kinds: " + seen.Count);
        }

        internal static void RequestStorage()
        {
            if (Busy || Mod.Instance == null || !NearStorage()) return;
            if (Storage.Browsing()) { Storage.Later(); return; }
            Mod.Instance.StartCoroutine(StorageRoutine());
        }

        private static IEnumerator StorageRoutine()
        {
            Busy = true;
            try
            {
                yield return Mod.Instance.StartCoroutine(Scan(WinByLocation, 381));
                if (_scanOk) KeepStorage();
                else Journal.Trace("[art] storage read incomplete, keeping previous memory");
            }
            finally { Busy = false; }
        }

        internal static void RequestWear()
        {
            try
            {
                EnsureListeners();
                Send(new InventoryWearRequest());
            }
            catch (System.Exception e) { Journal.Caught("[art] worn items request: " + e.Message); }
        }

        internal static bool NearStorage()
        {
            try { return AtStorage(); }
            catch { return false; }
        }

        private static bool AtStorage()
        {
            var map = LastMap;
            if (map == null || map.SceneObjects == null) return false;
            foreach (var so in map.SceneObjects)
                if (so != null && (so.ObjectType == EObjectType.PersonalStoragePut || so.ObjectType == EObjectType.PersonalStorageGet))
                    return true;
            return false;
        }

        private static int StorageDoor()
        {
            var map = LastMap;
            if (map == null || map.SceneObjects == null) { Journal.Warn("[art] bank map not parsed"); return 0; }
            int found = 0;
            var sb = new System.Text.StringBuilder();
            foreach (var so in map.SceneObjects)
            {
                if (so == null || so.ObjectType != EObjectType.Link) continue;
                sb.Append("id=").Append(so.Id).Append(" sn=").Append(so.SceneObjectName)
                  .Append(" txt=").Append(so.Text).Append(" img=").Append(so.SpriteName).Append("; ");
                string n = (so.SceneObjectName ?? "") + " " + (so.Text ?? "") + " " + (so.SpriteName ?? "");
                if (found == 0 && (Has(n, "safe") || Has(n, "storage") || Has(n, "vault") || Has(n, "box")))
                    found = so.Id;
            }
            Journal.Trace("[art] location doors " + GameState.Location() + ": " + sb + "-> storage: " + (found > 0 ? found.ToString() : "not found"));
            return found;
        }

        private static bool Has(string s, string part) => s.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        private static IEnumerator Scan(int window, short response)
        {
            EnsureListeners();
            Scanned.Clear();
            GotTabs.Clear();
            _tabs = null;
            _tabsWindow = window;
            _tabsAltWindow = window == WinByLocation ? GameState.Location() : window;
            _scanOk = false;

            Send(new GetThingsTabsRequest(window));
            float t = 0f;
            while (t < 5f && _tabs == null) { yield return null; t += Time.unscaledDeltaTime; }
            if (_tabs == null) yield break;

            var tabs = new List<int>(_tabs);
            foreach (int tab in tabs)
            {
                Send(new GetTabContentRequest(tab, window));
                yield return null;
            }

            t = 0f;
            while (t < 5f && GotTabs.Count < tabs.Count) { yield return null; t += Time.unscaledDeltaTime; }
            _scanOk = tabs.All(tab => GotTabs.Contains(tab));
        }

        internal static IEnumerator FetchWear() => ScanWear();

        internal static bool WearArrived => _gotWear;

        private static IEnumerator ScanWear()
        {
            EnsureListeners();
            Worn.Clear();
            _slotsFresh = false;
            _gotWear = false;
            Send(new InventoryWearRequest());
            float t = 0f;
            while (t < 5f && !_gotWear) { yield return null; t += Time.unscaledDeltaTime; }
        }

        private static IEnumerator Act(int inv, int button, int window, int tab, int qty)
        {
            lock (Ctx) Ctx.Remove(inv);
            Send(new ContextActionRequest(inv, button, window, tab, qty));
            float t = 0f;
            while (t < 5f)
            {
                bool has;
                lock (Ctx) has = Ctx.ContainsKey(inv);
                if (has) break;
                yield return null;
                t += Time.unscaledDeltaTime;
            }
            lock (Ctx)
            {
                if (Ctx.TryGetValue(inv, out var r))
                {
                    _lastOk = r.Ok;
                    _lastErr = r.Ok ? "" : (r.Err ?? "");
                    if (r.Ok)
                        Journal.Seldom("[art] button " + button + " stack " + inv + " window " + window + " tab " + tab + " -> ok");
                    else
                        Journal.Warn("[art] button " + button + " stack " + inv + " window " + window + " tab " + tab
                                               + " -> refused: " + r.Err);
                }
                else
                {
                    _lastOk = false;
                    _lastErr = "server did not respond";
                    Journal.Warn("[art] button " + button + " stack " + inv + " window " + window + " tab " + tab
                                           + " -> server did not respond");
                }
                Ctx.Remove(inv);
            }
        }

        internal static IEnumerator Move(int id, bool toBox, int tab, int qty)
        {
            EnsureListeners();
            return Act(id, toBox ? BtnPutToBox : BtnGetFromBox, toBox ? WinBox : WinByLocation, tab, qty);
        }

        internal struct Pile
        {
            internal int Inv, Tab, ThingId, Qty;
        }

        internal static IEnumerator ReadPiles(bool box, List<Pile> into)
        {
            into.Clear();
            yield return Mod.Instance.StartCoroutine(Scan(box ? WinByLocation : WinInventory, (short)(box ? 381 : 380)));
            if (!_scanOk) yield break;
            foreach (var it in Scanned)
                if (it.ThingId > 0 && it.Qty > 0) into.Add(new Pile { Inv = it.Inv, Tab = it.Tab, ThingId = it.ThingId, Qty = it.Qty });
            if (box) KeepStorage();
        }

        internal static bool ReadOk => _scanOk;

        internal static IEnumerator Craft(int recipeInv, int tab, int runs)
        {
            EnsureListeners();
            return Act(recipeInv, BtnCraft, WinInventory, tab, runs);
        }

        internal static bool Moved => _lastOk;

        internal static string MoveError => _lastErr;

        internal static void Reload(int tab, bool toBox) => Send(new GetTabContentRequest(tab, toBox ? WinBox : WinByLocation));
    }
}
