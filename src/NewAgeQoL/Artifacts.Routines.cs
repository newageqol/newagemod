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
        private static IEnumerator StashRoutine()
        {
            Busy = true;
            try
            {
                if (ManikinOn && HasStash)
                {
                    Say(Lang.T("запасной набор уже надет, сначала верни вещи"));
                    yield break;
                }

                yield return Plugin.Instance.StartCoroutine(EnsureStorage());
                if (!AtStorage()) { Say(Lang.T("не дошёл до хранилища (см. лог)")); yield break; }

                Say(Lang.T("смотрю, что надето"));
                yield return Plugin.Instance.StartCoroutine(ScanWear());
                var plan = Manikin.Saved();
                var worn = Worn.Where(w => w != null && w.ThingId > 0 && w.SlotId > 0
                                           && !(plan.TryGetValue(w.SlotId, out int kept) && kept == w.ThingId)).ToList();

                var memory = worn.Select(w => new Slot { ThingId = w.ThingId, SlotId = w.SlotId }).ToList();
                var fresh = new List<Slot>(memory);
                var earlier = Recall();
                foreach (var o in earlier)
                {
                    int at = fresh.FindIndex(m => m.ThingId == o.ThingId && m.SlotId == o.SlotId);
                    if (at >= 0) fresh.RemoveAt(at);
                    else memory.Add(o);
                }
                if (memory.Count > 0) Remember(memory);

                var kit = new Dictionary<int, int>();
                foreach (var pair in plan)
                {
                    if (WornSlots().TryGetValue(pair.Key, out var on) && on != null && on.ThingId == pair.Value) continue;
                    kit.TryGetValue(pair.Value, out int n);
                    kit[pair.Value] = n + 1;
                }

                if (worn.Count > 0)
                {
                    Say(Lang.F("снимаю надетое: {0}", worn.Count));
                    int off = 0;
                    foreach (var w in worn)
                    {
                        yield return Plugin.Instance.StartCoroutine(
                            Act(w.InventoryId, BtnTakeOff, WinInventory, 1, 1));
                        off++;
                        Step(Lang.F("снимаю надетое: {0} из {1}", off, worn.Count));
                    }
                    yield return Wait(0.2f);
                }

                Say(Lang.T("собираю вещи для хранилища"));
                yield return Plugin.Instance.StartCoroutine(Scan(WinBox, 380));
                var store = new Dictionary<int, int>();
                foreach (var m in memory)
                {
                    store.TryGetValue(m.ThingId, out int n);
                    store[m.ThingId] = n + 1;
                }
                var listedAll = new Dictionary<int, int>(store);
                foreach (var pair in kit)
                    if (store.TryGetValue(pair.Key, out int n))
                        store[pair.Key] = n > pair.Value ? n - pair.Value : 0;
                if (earlier.Count == 0) KeepSpare(SpareInBag(worn));
                var bagArt = new Dictionary<int, int>();
                foreach (var it in Scanned)
                {
                    if (!Guarded(it.Rarity) || it.ThingId <= 0 || it.Qty <= 0) continue;
                    bagArt.TryGetValue(it.ThingId, out int had);
                    bagArt[it.ThingId] = had + it.Qty;
                }
                int loose = 0;
                foreach (var pair in bagArt)
                {
                    listedAll.TryGetValue(pair.Key, out int listed);
                    kit.TryGetValue(pair.Key, out int forKit);
                    int unlisted = pair.Value - listed;
                    if (unlisted <= 0) continue;
                    for (int i = 0; i < unlisted; i++) memory.Add(new Slot { ThingId = pair.Key, SlotId = 0 });
                    loose += unlisted;
                    int extra = pair.Value - (listed > forKit ? listed : forKit);
                    if (extra <= 0) continue;
                    store.TryGetValue(pair.Key, out int toBox);
                    store[pair.Key] = toBox + extra;
                }
                if (loose > 0)
                {
                    Plugin.Trace("[art] artifacts and mythic items lying in the bag go to storage too: " + loose);
                    Remember(memory);
                }
                var art = new List<Item>();
                foreach (var it in Scanned)
                {
                    if (!store.TryGetValue(it.ThingId, out int left) || left <= 0 || it.Qty <= 0) continue;
                    int qty = it.Qty < left ? it.Qty : left;
                    store[it.ThingId] = left - qty;
                    var copy = it;
                    copy.Qty = qty;
                    art.Add(copy);
                }
                if (art.Count == 0)
                {
                    if (memory.Count == 0) Say(Lang.T("вещей для хранилища не нашёл"));
                    yield return Plugin.Instance.StartCoroutine(DressManikin());
                    yield break;
                }

                int total = art.Sum(i => i.Qty);
                Say(Lang.F("кладу в хранилище: {0}", total));
                int done = 0;
                foreach (var it in art)
                {
                    yield return Plugin.Instance.StartCoroutine(Act(it.Inv, BtnPutToBox, WinBox, it.Tab, it.Qty));
                    if (_lastOk) done += it.Qty;
                    Step(Lang.F("кладу в хранилище: {0} из {1}", done, total));
                }

                Say(done < total ? Lang.F("сдал в хранилище: {0}, осталось в сумке: {1}", done, total - done)
                                 : Lang.F("сдал в хранилище: {0}", done));
                yield return Plugin.Instance.StartCoroutine(DressManikin());
            }
            finally { Busy = false; }
        }

        private static IEnumerator RestoreRoutine()
        {
            Busy = true;
            try
            {
                var memory = Recall();
                if (memory.Count == 0) { Say(Lang.T("список пуст — сначала сдай вещи")); yield break; }

                yield return Plugin.Instance.StartCoroutine(EnsureStorage());
                if (!AtStorage()) { Say(Lang.T("не дошёл до хранилища (см. лог)")); yield break; }

                yield return Plugin.Instance.StartCoroutine(ScanWear());
                bool sure = _gotWear;
                yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
                sure &= _scanOk;

                var have = new Dictionary<int, int>();
                foreach (var w in Worn)
                {
                    if (w == null || w.ThingId <= 0) continue;
                    have.TryGetValue(w.ThingId, out int had);
                    have[w.ThingId] = had + 1;
                }
                foreach (var it in Scanned)
                {
                    if (it.ThingId <= 0 || it.Qty <= 0) continue;
                    have.TryGetValue(it.ThingId, out int had);
                    have[it.ThingId] = had + it.Qty;
                }

                Say(Lang.T("смотрю хранилище"));
                yield return Plugin.Instance.StartCoroutine(Scan(WinByLocation, 381));
                KeepStorage();
                Plugin.Trace("[art] visible in storage " + Scanned.Count + ": "
                                    + string.Join(", ", Scanned.Select(i => i.ThingId + "/stack" + i.Inv + "/tab" + i.Tab + "/qty" + i.Qty).ToArray()));
                sure &= _scanOk;

                int gone = 0;
                if (sure)
                {
                    var anywhere = new Dictionary<int, int>(have);
                    foreach (var it in Scanned)
                    {
                        if (it.ThingId <= 0 || it.Qty <= 0) continue;
                        anywhere.TryGetValue(it.ThingId, out int had);
                        anywhere[it.ThingId] = had + it.Qty;
                    }
                    var found = new List<Slot>();
                    var lost = new System.Text.StringBuilder();
                    foreach (var m in memory)
                    {
                        if (anywhere.TryGetValue(m.ThingId, out int left) && left > 0)
                        {
                            anywhere[m.ThingId] = left - 1;
                            found.Add(m);
                            continue;
                        }
                        gone++;
                        lost.Append(Name(m.ThingId)).Append(" (").Append(Manikin.SlotName(m.SlotId)).Append("); ");
                    }
                    if (gone > 0)
                    {
                        Plugin.Warn("[return] gone from storage, bag and body, dropped from the list: " + lost);
                        memory = found;
                        Remember(memory);
                    }
                }
                else Plugin.Warn("[return] storage, bag or worn list did not arrive, nothing is dropped from the list");

                var need = new Dictionary<int, int>();
                foreach (var m in memory)
                {
                    need.TryGetValue(m.ThingId, out int n);
                    need[m.ThingId] = n + 1;
                }
                var usable = new Dictionary<int, int>(have);
                foreach (var pair in BagSpare())
                {
                    if (!usable.TryGetValue(pair.Key, out int all)) continue;
                    usable[pair.Key] = all > pair.Value ? all - pair.Value : 0;
                    Plugin.Trace("[return] " + Name(pair.Key) + ": " + pair.Value + " lay in the bag before the spare set, not counted as part of the main set");
                }
                foreach (int thing in new List<int>(need.Keys))
                {
                    if (!usable.TryGetValue(thing, out int mine) || mine <= 0) continue;
                    need[thing] = need[thing] > mine ? need[thing] - mine : 0;
                }

                var take = new List<Item>();
                foreach (var it in Scanned)
                {
                    if (!need.TryGetValue(it.ThingId, out int left) || left <= 0) continue;
                    int qty = it.Qty < left ? it.Qty : left;
                    need[it.ThingId] = left - qty;
                    var copy = it;
                    copy.Qty = qty;
                    take.Add(copy);
                }

                int done = 0;
                if (take.Count > 0)
                {
                    int total = take.Sum(i => i.Qty);
                    Say(Lang.F("забираю из хранилища: {0}", total));
                    foreach (var it in take)
                    {
                        yield return Plugin.Instance.StartCoroutine(Act(it.Inv, BtnGetFromBox, WinByLocation, it.Tab, it.Qty));
                        if (_lastOk) done += it.Qty;
                        Step(Lang.F("забираю из хранилища: {0} из {1}", done, total));
                    }
                    yield return Wait(0.25f);
                    yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
                }
                else Say(Lang.T("в хранилище нет вещей из списка, смотрю сумку"));

                yield return Plugin.Instance.StartCoroutine(UndressManikin(memory));

                var already = new Dictionary<int, int>();
                foreach (var w in Worn)
                {
                    if (w == null || w.ThingId <= 0) continue;
                    already.TryGetValue(w.ThingId, out int had);
                    already[w.ThingId] = had + 1;
                }

                var dress = new List<Slot>();
                foreach (var m in memory.Where(x => x.SlotId > 0).OrderBy(x => x.SlotId))
                {
                    if (_exact)
                    {
                        bool inPlace = false;
                        foreach (var w in Worn)
                            if (w != null && w.SlotId == m.SlotId && w.ThingId == m.ThingId) { inPlace = true; break; }
                        if (!inPlace) dress.Add(m);
                        continue;
                    }
                    if (already.TryGetValue(m.ThingId, out int left) && left > 0)
                    {
                        already[m.ThingId] = left - 1;
                        continue;
                    }
                    dress.Add(m);
                }
                if (dress.Count > 0)
                {
                    var plan = new System.Text.StringBuilder();
                    foreach (var d in dress) plan.Append(Name(d.ThingId)).Append(" -> ").Append(Manikin.SlotName(d.SlotId)).Append("; ");
                    Plugin.Trace("[return] to wear: " + plan);
                }

                int back = 0;
                if (dress.Count > 0)
                {
                    var busySlots = Worn
                        .Where(w => dress.Any(d => d.SlotId == w.SlotId && d.ThingId != w.ThingId))
                        .ToList();

                    if (busySlots.Count > 0)
                    {
                        Say(Lang.F("освобождаю слоты: {0}", busySlots.Count));
                        foreach (var w in busySlots)
                            yield return Plugin.Instance.StartCoroutine(
                                Act(w.InventoryId, BtnTakeOff, WinInventory, 1, 1));
                        yield return Wait(0.2f);
                        yield return Plugin.Instance.StartCoroutine(ScanWear());
                        yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
                    }

                    Say(Lang.F("надеваю: {0}", dress.Count));
                    var used = new HashSet<int>();
                    foreach (var d in dress)
                    {
                        yield return Plugin.Instance.StartCoroutine(Put(d.ThingId, d.SlotId, used));
                        if (_put) back++;
                        Step(Lang.F("надеваю: {0} из {1}", back, dress.Count));
                    }
                }

                yield return Wait(0.2f);
                yield return Plugin.Instance.StartCoroutine(ReturnTaken(memory));
                yield return Plugin.Instance.StartCoroutine(ScanWear());
                yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));

                var wornLeft = Worn.Select(w => w.ThingId).ToList();
                var bagLeft = Scanned.Where(i => i.Qty > 0).SelectMany(i => Enumerable.Repeat(i.ThingId, i.Qty)).ToList();
                var missed = new List<Slot>();
                foreach (var m in memory)
                {
                    bool ok = m.SlotId > 0 ? wornLeft.Remove(m.ThingId) : bagLeft.Remove(m.ThingId);
                    if (!ok) missed.Add(m);
                }

                if (missed.Count > 0)
                {
                    var lost = new System.Text.StringBuilder();
                    foreach (var m in missed) lost.Append(Name(m.ThingId)).Append(" (").Append(Manikin.SlotName(m.SlotId)).Append("); ");
                    Plugin.Warn("[return] not returned: " + lost);
                    var now = new System.Text.StringBuilder();
                    foreach (var w in Worn)
                        if (w != null && w.ThingId > 0)
                            now.Append(Manikin.SlotName(w.SlotId)).Append('=').Append(Name(w.ThingId)).Append("; ");
                    Plugin.Warn("[return] worn in the end: " + now);
                }

                if (missed.Count == 0)
                {
                    ManikinOn = false;
                    Forget();
                    KeepSpare(new Dictionary<int, int>());
                    Say(Lang.F("вернул {0}, надел {1}", memory.Count, back)
                        + (gone > 0 ? Lang.F(", нет нигде: {0}", gone) : ""));
                }
                else
                {
                    Remember(memory);
                    Say(Lang.F("вернул {0}, осталось {1}", memory.Count - missed.Count, missed.Count)
                        + (gone > 0 ? Lang.F(", нет нигде: {0}", gone) : "") + Lang.T(" — нажми ещё раз"));
                }
            }
            finally { Busy = false; }
        }

        private static IEnumerator SwitchRoutine(int kit)
        {
            Busy = true;
            try
            {
                yield return Plugin.Instance.StartCoroutine(EnsureStorage());
                if (!AtStorage()) { Say(Lang.T("не дошёл до хранилища (см. лог)")); yield break; }
                Manikin.Active = kit;
                ManikinOn = true;
                Plugin.Trace("[kit] switching to spare kit " + (kit + 1) + ", main set stays in storage");
                Say(Lang.F("меняю на набор {0}", kit + 1));
                yield return Plugin.Instance.StartCoroutine(DressManikin());
                yield return Plugin.Instance.StartCoroutine(PutAwayOld());
            }
            finally { Busy = false; }
        }

        private static IEnumerator PutAwayOld()
        {
            if (!AtStorage()) yield break;
            yield return Plugin.Instance.StartCoroutine(ScanWear());

            var keep = new Dictionary<int, int>();
            foreach (var pair in Manikin.Saved())
            {
                keep.TryGetValue(pair.Value, out int n);
                keep[pair.Value] = n + 1;
            }
            foreach (var w in Worn)
                if (w != null && keep.TryGetValue(w.ThingId, out int n) && n > 0) keep[w.ThingId] = n - 1;

            var taken = TakenOut();
            var main = new Dictionary<int, int>();
            foreach (var m in Recall())
            {
                if (m.ThingId <= 0) continue;
                main.TryGetValue(m.ThingId, out int n);
                main[m.ThingId] = n + 1;
            }

            yield return Plugin.Instance.StartCoroutine(Scan(WinBox, 380));
            var back = new List<Item>();
            var fromTaken = new List<int>();
            var strays = new List<int>();
            foreach (var it in Scanned)
            {
                if (it.ThingId <= 0 || it.Qty <= 0) continue;
                int spare = it.Qty;
                if (keep.TryGetValue(it.ThingId, out int hold) && hold > 0)
                {
                    int stay = hold < spare ? hold : spare;
                    keep[it.ThingId] = hold - stay;
                    spare -= stay;
                }
                if (spare <= 0) continue;
                taken.TryGetValue(it.ThingId, out int t);
                main.TryGetValue(it.ThingId, out int m);
                int qty = spare < t + m ? spare : t + m;
                int stray = Guarded(it.Rarity) ? spare - qty : 0;
                if (qty + stray <= 0) continue;
                int ft = qty < t ? qty : t;
                taken[it.ThingId] = t - ft;
                main[it.ThingId] = m - (qty - ft);
                var copy = it;
                copy.Qty = qty + stray;
                back.Add(copy);
                fromTaken.Add(ft);
                strays.Add(stray);
            }
            if (back.Count == 0) yield break;

            int total = back.Sum(i => i.Qty);
            Say(Lang.F("убираю в хранилище прошлый набор: {0}", total));
            int done = 0;
            var memory = Recall();
            int added = 0;
            for (int i = 0; i < back.Count; i++)
            {
                var it = back[i];
                yield return Plugin.Instance.StartCoroutine(Act(it.Inv, BtnPutToBox, WinBox, it.Tab, it.Qty));
                if (_lastOk)
                {
                    done += it.Qty;
                    for (int k = 0; k < strays[i]; k++) memory.Add(new Slot { ThingId = it.ThingId, SlotId = 0 });
                    added += strays[i];
                }
                else
                {
                    taken.TryGetValue(it.ThingId, out int t);
                    taken[it.ThingId] = t + fromTaken[i];
                }
            }
            var left = new Dictionary<int, int>();
            foreach (var pair in taken) if (pair.Value > 0) left[pair.Key] = pair.Value;
            KeepTaken(left);
            if (added > 0) Remember(memory);
            Plugin.Trace("[kit] previous kit put away: " + done + " of " + total + ", new artifacts from the bag " + added);
            yield return Wait(0.25f);
            yield return Plugin.Instance.StartCoroutine(Scan(WinByLocation, 381));
            KeepStorage();
            yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
            Say(done < total ? Lang.F("сменил набор, в хранилище убрал {0}, осталось в сумке {1}", done, total - done)
                             : Lang.F("сменил набор, в хранилище убрал {0}", done));
        }

        private static bool ManikinOn
        {
            get { return Plugin.CfgManikinOn != null && Plugin.CfgManikinOn.Value; }
            set { if (Plugin.CfgManikinOn != null) Plugin.CfgManikinOn.Value = value; }
        }

        private static IEnumerator DressManikin()
        {
            var plan = Manikin.Saved();
            if (plan.Count == 0) yield break;

            yield return Plugin.Instance.StartCoroutine(ScanWear());
            var worn = WornSlots();

            if (!ManikinOn)
            {
                var before = Recall();
                foreach (var pair in worn)
                {
                    var w = pair.Value;
                    if (w == null || w.ThingId <= 0) continue;
                    if (!before.Any(m => m.ThingId == w.ThingId && m.SlotId == pair.Key))
                        before.Add(new Slot { ThingId = w.ThingId, SlotId = pair.Key });
                }
                Remember(before);
            }

            var need = new Dictionary<int, int>();
            foreach (var pair in plan)
            {
                int n;
                need.TryGetValue(pair.Value, out n);
                need[pair.Value] = n + 1;
            }

            var stay = new HashSet<int>();
            foreach (var pair in plan)
            {
                InventoryWearResponseMessageItem item;
                if (!worn.TryGetValue(pair.Key, out item) || item == null || item.ThingId != pair.Value) continue;
                int n;
                if (!need.TryGetValue(pair.Value, out n) || n <= 0) continue;
                need[pair.Value] = n - 1;
                stay.Add(pair.Key);
            }
            var free = new List<InventoryWearResponseMessageItem>();
            foreach (var pair in worn)
            {
                var item = pair.Value;
                if (item == null || stay.Contains(pair.Key)) continue;
                free.Add(item);
            }

            int missing = 0;
            foreach (var pair in need) if (pair.Value > 0) missing += pair.Value;
            if (free.Count == 0 && missing == 0) { ManikinOn = true; Say(Lang.T("запасной набор уже надет")); yield break; }

            var wish = new System.Text.StringBuilder();
            foreach (var pair in need)
                if (pair.Value > 0) wish.Append(Name(pair.Key)).Append(" x").Append(pair.Value).Append("; ");
            Plugin.Trace("[kit] to wear: " + (wish.Length > 0 ? wish.ToString() : "nothing")
                                + " | extra to remove: " + free.Count);
            Say(Lang.T("переодеваюсь в запасной набор"));

            if (free.Count > 0)
            {
                Say(Lang.F("освобождаю слоты: {0}", free.Count));
                foreach (var w in free)
                    yield return Plugin.Instance.StartCoroutine(
                        Act(w.InventoryId, BtnTakeOff, WinInventory, 1, 1));
                yield return Wait(0.2f);
            }
            yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));

            var lack = new Dictionary<int, int>();
            foreach (var pair in need)
            {
                if (pair.Value <= 0) continue;
                int have = 0;
                foreach (var it in Scanned) if (it.ThingId == pair.Key) have += it.Qty;
                if (have < pair.Value) lack[pair.Key] = pair.Value - have;
            }

            if (lack.Count > 0 && AtStorage())
            {
                yield return Plugin.Instance.StartCoroutine(Scan(WinByLocation, 381));
                var take = new List<Item>();
                foreach (var it in Scanned)
                {
                    int left;
                    if (!lack.TryGetValue(it.ThingId, out left) || left <= 0) continue;
                    int qty = it.Qty < left ? it.Qty : left;
                    lack[it.ThingId] = left - qty;
                    var copy = it;
                    copy.Qty = qty;
                    take.Add(copy);
                }
                var missed = new System.Text.StringBuilder();
                foreach (var pair in lack)
                    if (pair.Value > 0) missed.Append(Name(pair.Key)).Append(" x").Append(pair.Value).Append("; ");
                if (missed.Length > 0)
                    Plugin.Warn("[kit] not found in storage: " + missed);

                if (take.Count > 0)
                {
                    var out_of_box = TakenOut();
                    foreach (var it in take)
                    {
                        out_of_box.TryGetValue(it.ThingId, out int had);
                        out_of_box[it.ThingId] = had + it.Qty;
                    }
                    KeepTaken(out_of_box);

                    Say(Lang.F("беру из хранилища: {0}", take.Sum(i => i.Qty)));
                    foreach (var it in take)
                        yield return Plugin.Instance.StartCoroutine(Act(it.Inv, BtnGetFromBox, WinByLocation, it.Tab, it.Qty));
                    yield return Wait(0.25f);
                    yield return Plugin.Instance.StartCoroutine(Scan(WinByLocation, 381));
                    KeepStorage();
                }
                yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
            }

            var order = new List<int>(plan.Keys);
            order.Sort();
            var used = new HashSet<int>();
            int on = 0, lost = 0;
            foreach (int slot in order)
            {
                if (stay.Contains(slot)) continue;
                int thing = plan[slot];
                int n;
                if (!need.TryGetValue(thing, out n) || n <= 0) continue;
                need[thing] = n - 1;
                yield return Plugin.Instance.StartCoroutine(Put(thing, slot, used));
                if (_put) { on++; Step(Lang.F("надеваю запасной набор: {0}", on)); }
                else lost++;
            }

            yield return Wait(0.2f);
            yield return Plugin.Instance.StartCoroutine(ScanWear());
            ManikinOn = true;
            var notOn = new System.Text.StringBuilder();
            foreach (var pair in plan)
            {
                bool onMe = false;
                foreach (var w in Worn) if (w != null && w.ThingId == pair.Value) { onMe = true; break; }
                if (!onMe) notOn.Append(Name(pair.Value)).Append(" (").Append(Manikin.SlotName(pair.Key)).Append("); ");
            }
            if (notOn.Length > 0)
            {
                var now = new System.Text.StringBuilder();
                foreach (var w in Worn)
                    if (w != null && w.ThingId > 0)
                        now.Append(Manikin.SlotName(w.SlotId)).Append('=').Append(Name(w.ThingId)).Append("; ");
                Plugin.Warn("[kit] left unworn: " + notOn);
                Plugin.Warn("[kit] worn in the end: " + now);
            }
            Say(lost > 0 ? Lang.F("переоделся: надел {0}, не нашёл {1}", on, lost) : Lang.F("переоделся: надел {0}", on));
        }

        private static string Name(int thingId)
        {
            string name = Flasks.DisplayName(thingId);
            return (string.IsNullOrEmpty(name) ? "item" : "\"" + name + "\"") + " " + thingId;
        }

        private static Dictionary<int, int> TakenOut()
        {
            var map = new Dictionary<int, int>();
            string raw = Plugin.CfgManikinTaken != null ? Plugin.CfgManikinTaken.Value ?? "" : "";
            foreach (var part in raw.Split(','))
            {
                var pair = part.Split(':');
                if (pair.Length != 2) continue;
                if (!int.TryParse(pair[0].Trim(), out int thing) || !int.TryParse(pair[1].Trim(), out int qty)) continue;
                if (thing > 0 && qty > 0) map[thing] = qty;
            }
            return map;
        }

        private static void KeepTaken(Dictionary<int, int> map)
        {
            if (Plugin.CfgManikinTaken == null) return;
            var text = new System.Text.StringBuilder();
            foreach (var pair in map)
            {
                if (pair.Value <= 0) continue;
                if (text.Length > 0) text.Append(',');
                text.Append(pair.Key).Append(':').Append(pair.Value);
            }
            Plugin.CfgManikinTaken.Value = text.ToString();
        }

        private static Dictionary<int, int> SpareInBag(List<InventoryWearResponseMessageItem> takenOff)
        {
            var off = new Dictionary<int, int>();
            foreach (var w in takenOff)
            {
                off.TryGetValue(w.ThingId, out int n);
                off[w.ThingId] = n + 1;
            }
            var spare = new Dictionary<int, int>();
            foreach (var it in Scanned)
            {
                if (it.ThingId <= 0 || it.Qty <= 0 || Guarded(it.Rarity) || !off.ContainsKey(it.ThingId)) continue;
                spare.TryGetValue(it.ThingId, out int n);
                spare[it.ThingId] = n + it.Qty;
            }
            foreach (var pair in off)
                if (spare.TryGetValue(pair.Key, out int all)) spare[pair.Key] = all - pair.Value;
            return spare;
        }

        private static Dictionary<int, int> BagSpare()
        {
            var map = new Dictionary<int, int>();
            string raw = Plugin.CfgManikinSpare != null ? Plugin.CfgManikinSpare.Value ?? "" : "";
            foreach (var part in raw.Split(','))
            {
                var pair = part.Split(':');
                if (pair.Length != 2) continue;
                if (!int.TryParse(pair[0].Trim(), out int thing) || !int.TryParse(pair[1].Trim(), out int qty)) continue;
                if (thing > 0 && qty > 0) map[thing] = qty;
            }
            return map;
        }

        private static void KeepSpare(Dictionary<int, int> map)
        {
            if (Plugin.CfgManikinSpare == null) return;
            var text = new System.Text.StringBuilder();
            foreach (var pair in map)
            {
                if (pair.Value <= 0) continue;
                if (text.Length > 0) text.Append(',');
                text.Append(pair.Key).Append(':').Append(pair.Value);
            }
            Plugin.CfgManikinSpare.Value = text.ToString();
            if (text.Length > 0) Plugin.Trace("[art] lying in the bag besides the main set: " + text);
        }

        private static IEnumerator ReturnTaken(List<Slot> memory)
        {
            var taken = TakenOut();
            if (taken.Count == 0 || !AtStorage()) yield break;

            var mine = new Dictionary<int, int>();
            foreach (var m in memory)
            {
                if (m.SlotId != 0) continue;
                mine.TryGetValue(m.ThingId, out int had);
                mine[m.ThingId] = had + 1;
            }

            yield return Plugin.Instance.StartCoroutine(Scan(WinBox, 380));
            var back = new List<Item>();
            foreach (var it in Scanned)
            {
                if (!taken.TryGetValue(it.ThingId, out int left) || left <= 0) continue;
                int spare = it.Qty;
                if (mine.TryGetValue(it.ThingId, out int hold) && hold > 0)
                {
                    int stay = hold < spare ? hold : spare;
                    mine[it.ThingId] = hold - stay;
                    spare -= stay;
                }
                if (spare <= 0) continue;
                int qty = spare < left ? spare : left;
                taken[it.ThingId] = left - qty;
                var copy = it;
                copy.Qty = qty;
                back.Add(copy);
            }

            if (back.Count > 0)
            {
                Say(Lang.F("возвращаю в хранилище: {0}", back.Sum(i => i.Qty)));
                foreach (var it in back)
                    yield return Plugin.Instance.StartCoroutine(Act(it.Inv, BtnPutToBox, WinBox, it.Tab, it.Qty));
                yield return Wait(0.25f);
                yield return Plugin.Instance.StartCoroutine(Scan(WinByLocation, 381));
                KeepStorage();
            }

            KeepTaken(new Dictionary<int, int>());
            yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
        }

        private static IEnumerator Put(int thing, int slot, HashSet<int> used)
        {
            _put = false;
            for (int attempt = 0; attempt < 2 && !_put; attempt++)
            {
                var found = default(Item);
                foreach (var it in Scanned)
                    if (it.ThingId == thing && !used.Contains(it.Inv)) { found = it; break; }
                if (found.Inv == 0)
                {
                    if (attempt > 0) break;
                    yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
                    used.Clear();
                    continue;
                }
                yield return Plugin.Instance.StartCoroutine(
                    Act(found.Inv, ExtraSlot(slot) ? BtnDressExtra : BtnDress, WinInventory, found.Tab, 1));
                if (_lastOk) { used.Add(found.Inv); _put = true; break; }
                yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
                used.Clear();
            }
            if (!_put)
                Plugin.Warn("[kit] failed to wear " + Name(thing) + " to slot " + slot + " (" + Manikin.SlotName(slot) + ")"
                                       + (_lastErr.Length > 0 ? ": " + _lastErr : ": item not in bag"));
        }

        private static IEnumerator UndressManikin(List<Slot> memory)
        {
            _exact = false;
            if (Manikin.Filled().Count == 0) yield break;
            _exact = true;

            var off = new List<InventoryWearResponseMessageItem>();
            foreach (var w in Worn)
            {
                if (w == null || w.ThingId <= 0) continue;
                bool keep = false;
                foreach (var m in memory)
                    if (m.SlotId == w.SlotId && m.ThingId == w.ThingId) { keep = true; break; }
                if (!keep) off.Add(w);
            }
            if (off.Count == 0) yield break;

            Say(Lang.F("снимаю запасной набор: {0}", off.Count));
            foreach (var w in off)
                yield return Plugin.Instance.StartCoroutine(
                    Act(w.InventoryId, BtnTakeOff, WinInventory, 1, 1));
            yield return Wait(0.2f);
            yield return Plugin.Instance.StartCoroutine(ScanWear());
            yield return Plugin.Instance.StartCoroutine(Scan(WinInventory, 380));
        }
    }
}
