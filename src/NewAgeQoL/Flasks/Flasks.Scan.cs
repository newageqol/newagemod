using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Thinginfo.Generalinfo;
using Transport.Messages.Responses.Things.Thingtabs;
using UnityEngine;

namespace NewAgeQoL
{
    internal static partial class Flasks
    {
        private static bool Gauge(int row, out int cur, out int max)
        {
            cur = 0; max = 0;
            try
            {
                var indicators = Controllers.User?.Indicators;
                if (indicators == null) return false;
                switch (row)
                {
                    case 0: cur = indicators.CurrentLife; max = indicators.MaxLife; break;
                    case 1: cur = indicators.CurrentMana; max = indicators.MaxMana; break;
                    case 2: cur = indicators.CurrentStamina; max = indicators.MaxStamina; break;
                    case 3: cur = indicators.CurrentExpower; max = indicators.MaxExpower; break;
                    default: return false;
                }
                return max > 0;
            }
            catch { return false; }
        }

        private static List<Stack> Stacks(int thingId)
        {
            lock (Scanned) return Scanned.Where(s => s.ThingId == thingId && s.Qty > 0).ToList();
        }

        private static void UpdateCounts()
        {
            if (_seen == 0 && !_scanFull) return;
            for (int row = 0; row < Rows; row++)
            {
                int id = Thing(row);
                Left[row] = id > 0 ? Stacks(id).Sum(s => s.Qty) : -1;
            }
        }

        private static IEnumerator EnsureScan(float maxAge)
        {
            while (_scanBusy) yield return null;
            if (RealTime.Now - _scanAt <= maxAge) yield break;
            _scanBusy = true;
            _busySince = RealTime.Now;
            System.Array.Clear(Checked, 0, Rows);
            try
            {
                yield return Mod.Instance.StartCoroutine(ScanRoutine());
                _scanAt = RealTime.Now;
                _scanOk = _seen > 0 || _scanFull;
            }
            finally { _scanBusy = false; }
        }

        private static IEnumerator ScanRoutine()
        {
            if (!EnsureListeners())
            {
                Journal.Trace("[flasks] bag scan: no game connection, listeners not attached");
                yield break;
            }
            Journal.Seldom("[flasks] bag scan started" + (BagOpen() ? ", bag open" : ""));
            _tabs = null;
            _seen = 0;
            _scanFull = false;
            lock (Scanned) { Scanned.Clear(); ScannedInv.Clear(); GotTabs.Clear(); }

            List<int> tabs;
            if (BagOpen())
            {
                tabs = new List<int> { AllTab };
            }
            else
            {
                if (!Send(new GetThingsTabsRequest(WinInventory)))
                {
                    Journal.Trace("[flasks] bag scan: tabs request not sent");
                    yield break;
                }

                float wait = RealTime.Now + 3f;
                while (_tabs == null && RealTime.Now < wait) yield return null;
                if (_tabs == null)
                {
                    Journal.Trace("[flasks] bag scan: tabs did not arrive within 3 s");
                    yield break;
                }
                if (_tabs.Count == 0)
                {
                    _scanFull = true;
                    Journal.Trace("[flasks] bag scan: game sent an empty tab list");
                    yield break;
                }
                tabs = new List<int>(_tabs);
            }

            Journal.Fresh("[flasks] bag scan: tabs " + tabs.Count + " (" + string.Join(",", tabs) + ")");
            foreach (int tab in tabs)
            {
                if (!Send(new GetTabContentRequest(tab, WinInventory)))
                {
                    Journal.Trace("[flasks] bag scan: request for tab " + tab + " not sent");
                    yield break;
                }
                yield return null;
            }

            float t = RealTime.Now + 3f;
            while (RealTime.Now < t)
            {
                int got;
                lock (Scanned) got = GotTabs.Count;
                if (got >= tabs.Count)
                {
                    _scanFull = tabs.Count > 0;
                    break;
                }
                yield return null;
            }
            int stacks, kinds;
            lock (Scanned)
            {
                stacks = Scanned.Count;
                var seen = new HashSet<int>();
                kinds = 0;
                foreach (var s in Scanned)
                    if (Consumable(s.SubType) && s.Qty > 0 && seen.Add(s.ThingId)) kinds++;
            }
            Journal.Trace("[flasks] bag scan finished: tabs received " + GotTabs.Count + " of " + tabs.Count
                         + ", items " + _seen + ", stacks " + stacks + ", of them flasks " + kinds);
            yield return null;
        }

        private static bool EnsureListeners()
        {
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null) return false;
                if (_listeners && ReferenceEquals(_boundTo, nc)) return true;
                nc.AddMessageListener(ResponseConsts.THING_TYPE_TABS_RESPONSE, OnTabs);
                nc.AddMessageListener(ResponseConsts.THING_TAB_INVENTORY_RESPONSE, OnTabContent);
                nc.AddMessageListener(ResponseConsts.GENERAL_THING_HINT_RESPONSE, OnThingInfo);
                nc.AddMessageListener(ResponseConsts.THING_CONTEXT_ACTION_RESPONSE, OnAction);
                nc.AddMessageListener(ResponseConsts.QUEST_REWARD_RESPONSE, OnGift);
                nc.AddMessageListener(ResponseConsts.UNITY3D_GET_DAILY_REWARD_RESPONSE, OnChest);
                _boundTo = nc;
                _listeners = true;
                return true;
            }
            catch { return false; }
        }

        private static void OnTabs(object m)
        {
            if (!_scanBusy) return;
            if (m is ThingTypeTabsResponseMessage t && t.TabIds != null && t.WindowId == WinInventory)
                _tabs = t.TabIds.Distinct().ToList();
        }

        private static void OnTabContent(object m)
        {
            if (!(m is ThingTabInventoryResponseMessage inv) || inv.WindowId != WinInventory || inv.Things == null) return;

            foreach (var th in inv.Things)
                if (th != null) Learn(th.ThingId, th.Image, th.Name);

            if (!_scanBusy) { Overhear(inv); return; }
            lock (Scanned)
            {
                GotTabs.Add(inv.TabNumber);
                _seen += inv.Things.Count;
                foreach (var th in inv.Things)
                {
                    if (th == null || th.Inventories == null) continue;
                    foreach (var ii in th.Inventories)
                    {
                        if (ii == null || ii.Quantity <= 0 || !ScannedInv.Add(ii.InventoryId)) continue;
                        Scanned.Add(new Stack
                        {
                            Inv = ii.InventoryId,
                            Tab = inv.TabNumber,
                            ThingId = th.ThingId,
                            Qty = ii.Quantity,
                            SubType = th.SubType,
                        });
                        NoteUse(th.ThingId, ii.CanUse ?? 0);
                        Note(th.ThingId, th.Image, th.SubType, th.Rarity, th.Level);
                    }
                }
            }
        }

        private static void Overhear(ThingTabInventoryResponseMessage inv)
        {
            try
            {
                if (AnyBusy) return;
                for (int row = 0; row < Rows; row++)
                {
                    int id = Thing(row);
                    if (id <= 0) continue;
                    int sum = 0;
                    bool seen = false;
                    foreach (var th in inv.Things)
                    {
                        if (th == null || th.ThingId != id || th.Inventories == null) continue;
                        seen = true;
                        foreach (var ii in th.Inventories)
                            if (ii != null && ii.Quantity > 0) sum += ii.Quantity;
                    }
                    if (seen) Left[row] = sum;
                }
            }
            catch (System.Exception slip) { Journal.Slip("[Flasks.Scan]", slip); }
        }

        private static void OnChest(object m)
        {
            Gift("chest opened");
        }

        private static void OnGift(object m)
        {
            Gift("quest reward");
        }

        private static void Gift(string why)
        {
            try
            {
                _chestAgain = RealTime.Now + 6f;
                RequestScanNow();
                Journal.Trace("[flasks] " + why + ": recounting stock");
            }
            catch (System.Exception slip) { Journal.Slip("[Flasks.Scan]", slip); }
        }

        private static void OnThingInfo(object m)
        {
            if (!(m is GeneralThingInfoMessage info)) return;
            Learn(info.ThingId, info.Image, info.Name);
            lock (Facts)
                Facts[info.ThingId] = new[] { info.SubType, info.Rarity, info.Level ?? 0, info.PreferableClassMask ?? 0 };
        }

        private static void OnAction(object m)
        {
            if (!(m is ThingContextActionResponseMessage r)) return;
            int left = -1;
            if (r.ChangesInTab != null)
                foreach (var ch in r.ChangesInTab)
                    if (ch != null && ch.Id == r.Id) left = ch.Quantity;
            lock (Ctx)
            {
                if (Awaited.ContainsKey(r.Id)) Ctx[r.Id] = (r.Success, r.Success ? null : r.ErrorMessage, left);
                else if (r.WindowId == WinInventory && r.ButtonId == BtnUse && r.ChangesInTab != null)
                {
                    int owner = int.MinValue;
                    foreach (var pair in Awaited)
                    {
                        if (pair.Value <= 0 || Ctx.ContainsKey(pair.Key)) continue;
                        foreach (var ch in r.ChangesInTab)
                            if (ch != null && ch.ThingId == pair.Value) { owner = pair.Key; break; }
                        if (owner != int.MinValue) break;
                    }
                    if (owner != int.MinValue) Ctx[owner] = (r.Success, r.Success ? null : r.ErrorMessage, -1);
                }
            }
            if (r.Success) Bought(r);
            if (r.Success && r.ChangesInTab != null)
                foreach (var ch in r.ChangesInTab)
                    if (ch != null && Teleports.Watched(ch.ThingId))
                    {
                        RequestScanNow();
                        Journal.Trace("[flasks] rune " + ch.ThingId + " moved: recounting bag");
                        break;
                    }
        }

        private static void Bought(ThingContextActionResponseMessage r)
        {
            try
            {
                bool buy = r.ButtonId == (int)EThingActionButton.BUY;
                bool got = !AnyBusy && (r.ButtonId == (int)EThingActionButton.USE || r.ButtonId == (int)EThingActionButton.GET_FROM_BOX);
                string why = buy ? "purchase" : "item used not by our button";
                if (r.ChangesInTab == null || r.ChangesInTab.Count == 0)
                {
                    if (!buy && !got) return;
                    RequestScanNow();
                    Journal.Trace("[flasks] " + why + " without change list: recounting stock");
                    return;
                }

                bool ours = false;
                for (int row = 0; row < Rows && !ours; row++)
                {
                    int id = Thing(row);
                    if (id <= 0) continue;
                    foreach (var ch in r.ChangesInTab)
                        if (ch != null && ch.ThingId == id) { ours = true; break; }
                }
                if (!ours && !buy && !got) return;

                if (ours && r.WindowId == WinInventory)
                {
                    lock (Scanned)
                    {
                        foreach (var ch in r.ChangesInTab)
                        {
                            if (ch == null) continue;
                            Note(ch.ThingId, ch.Image, ch.SubType, ch.Rarity, ch.Level);
                            NoteUse(ch.ThingId, ch.CanUseMask);
                            int at = -1;
                            for (int i = 0; i < Scanned.Count; i++) if (Scanned[i].Inv == ch.Id) { at = i; break; }
                            if (ch.Quantity <= 0)
                            {
                                if (at >= 0) Scanned.RemoveAt(at);
                                ScannedInv.Remove(ch.Id);
                                continue;
                            }
                            var stack = new Stack
                            {
                                Inv = ch.Id,
                                Tab = at >= 0 ? Scanned[at].Tab : r.TabId,
                                ThingId = ch.ThingId,
                                Qty = ch.Quantity,
                                SubType = ch.SubType,
                            };
                            if (at >= 0) Scanned[at] = stack; else Scanned.Add(stack);
                            ScannedInv.Add(ch.Id);
                        }
                    }
                    UpdateCounts();
                }

                RequestScanNow();
                Journal.Seldom("[flasks] " + (ours ? "our stock changed" : why) + ": recounting stock");
            }
            catch (System.Exception e) { Journal.Caught("[flasks] purchase: " + e.Message); }
        }

        private static void Await(int inv, int thing)
        {
            lock (Ctx)
            {
                Ctx.Remove(inv);
                Awaited[inv] = thing;
            }
        }

        private static void Unawait(int inv)
        {
            lock (Ctx)
            {
                Awaited.Remove(inv);
                Ctx.Remove(inv);
            }
        }

        private static void Unawaited(int thing)
        {
            if (thing <= 0) return;
            lock (Ctx)
            {
                var gone = new List<int>();
                foreach (var pair in Awaited)
                    if (pair.Value == thing) gone.Add(pair.Key);
                foreach (int inv in gone)
                {
                    Awaited.Remove(inv);
                    Ctx.Remove(inv);
                }
            }
        }

        private static bool Flowing()
        {
            var nc = NetworkConnection.Instance;
            return nc != null && nc.DispatchingEnabled;
        }

        private static bool Take(int inv, out bool ok, out string err, out int left)
        {
            lock (Ctx)
            {
                if (Ctx.TryGetValue(inv, out var v))
                {
                    Ctx.Remove(inv);
                    ok = v.Ok; err = v.Err; left = v.Left;
                    return true;
                }
            }
            ok = false; err = null; left = -1;
            return false;
        }

        private static bool Connected()
        {
            try
            {
                var nc = NetworkConnection.Instance;
                return nc != null && nc.IsConnected();
            }
            catch { return false; }
        }

        private static bool Send(BaseRequest request)
        {
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return false;
                nc.SendRequest(request);
                return true;
            }
            catch (System.Exception e) { Journal.Fault("[flasks] " + e.Message); return false; }
        }

        private static IEnumerator Wait(float seconds)
        {
            float t = RealTime.Now + seconds;
            while (RealTime.Now < t) yield return null;
        }

        private static void Say(int row, string text)
        {
            Status = text;
            StatusAt = Time.unscaledTime;
            StatusRow = row;
            Journal.Trace("[flasks] " + text);
        }

        private static void Step(int row, string text)
        {
            RowMsg[row] = text;
            Status = Lang.T(Titles[row]) + ": " + text;
            StatusAt = Time.unscaledTime;
            StatusRow = row;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(AtlasUtils), nameof(AtlasUtils.ClearUnusedAtlases))]
    public static class AtlasDropPatch
    {
        private static void Postfix() => Flasks.DropIcons();
    }
}
