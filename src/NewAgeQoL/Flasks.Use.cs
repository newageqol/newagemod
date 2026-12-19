using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Thinginfo.Generalinfo;
using Transport.Messages.Responses.Things.Thingtabs;
using UnityEngine;

namespace NewAgeQoL
{
    internal static partial class Flasks
    {
        internal static void Tick()
        {
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + TickEvery;

            string scene = SideButtons.Scene();
            if (scene != _scene)
            {
                _scene = scene;
                DropIcons();
            }

            bool combat = SideButtons.InCombat();
            if (_wasCombat && !combat)
            {
                Forget();
                _refillAt = AnyVital() || On(Plugin.CfgChargesAfterFight) ? RealTime.Now + RefillDelay : 0f;
                _refillUntil = _refillAt > 0f ? _refillAt + RefillWatch : 0f;
                _recheck = false;
                System.Array.Clear(RefillDone, 0, Rows);
            }
            if (combat && !_wasCombat) { _resultIn = false; _freshIn = false; }
            if (combat) { _refillAt = 0f; _refillUntil = 0f; _recheck = false; }
            if (!combat && _freshIn && _refillAt > 0f && !_recheck)
            {
                _freshIn = false;
                _resultIn = false;
                if (_refillAt > RealTime.Now)
                {
                    Plugin.Seldom("[flasks] after fight: fresh numbers came " + (RealTime.Now - (_refillAt - RefillDelay)).ToString("0.00") + " s after the fight, refilling now");
                    _refillAt = RealTime.Now;
                }
            }
            _wasCombat = combat;

            for (int row = 0; row < Rows; row++)
            {
                int id = Id(row);
                string wish = Wish(row);
                if (WatchedId[row] == id && WatchedWish[row] == wish) continue;
                WatchedId[row] = id;
                WatchedWish[row] = wish;
                Left[row] = -1;
                Resolved[row] = 0;
                Checked[row] = false;
                Forget();
            }

            if (Plugin.Instance == null || combat || !SideButtons.InWorld())
            {
                if (Picking && RealTime.Now >= _whyAt)
                {
                    _whyAt = RealTime.Now + 3f;
                    Plugin.Trace("[flasks] scan not started: " + (Plugin.Instance == null ? "mod not ready"
                        : combat ? "in combat" : "game thinks I am not in the world"));
                }
                return;
            }
            Purse();
            if (_refillAt > 0f && RealTime.Now >= _refillAt && !AnyBusy && !_scanBusy)
            {
                _refillAt = 0f;
                Refill();
            }
            if (_chestAgain > 0f && RealTime.Now >= _chestAgain)
            {
                _chestAgain = 0f;
                RequestScanNow();
                Plugin.Trace("[flasks] reward: recounting stock again");
            }
            if (_scanBusy && RealTime.Now - _busySince > 15f)
            {
                _scanBusy = false;
                Plugin.Trace("[flasks] previous scan stuck over 15 s, releasing lock");
            }
            if (_scanBusy || AnyBusy || RealTime.Now < _nextScan)
            {
                if (Picking && RealTime.Now >= _whyAt)
                {
                    _whyAt = RealTime.Now + 3f;
                    Plugin.Trace("[flasks] scan postponed: " + (_scanBusy ? "previous one still running"
                        : AnyBusy ? "row busy" : "waiting " + (_nextScan - RealTime.Now).ToString("0.0") + " s more"));
                }
                return;
            }

            bool any = (Picking && !Fresh) || _wanted || Teleports.Want;
            for (int row = 0; row < Rows; row++) if (Shown(row)) any = true;
            if (!any)
            {
                if (Picking && !Fresh) Plugin.Trace("[flasks] scan skipped: no row configured, and the picker window does not count");
                return;
            }

            if (BagOpen() && !_urgent)
            {
                _nextScan = RealTime.Now + 5f;
                if (RealTime.Now >= _waited)
                {
                    _waited = RealTime.Now + 10f;
                    Plugin.Trace("[flasks] bag open: stock recount will wait");
                }
                return;
            }

            _urgent = false;
            _wanted = false;
            _nextScan = RealTime.Now + (_scanOk ? RescanEvery : 3f);
            Plugin.Seldom("[flasks] starting bag scan");
            Plugin.Instance.StartCoroutine(RefreshRoutine());
        }

        private static bool BagOpen()
        {
            try
            {
                foreach (var panel in Object.FindObjectsOfType<InventoryPanelContent>())
                {
                    if (panel == null || !panel.gameObject.activeInHierarchy) continue;
                    var rt = panel.transform as RectTransform;
                    if (rt == null || rt.rect.width < 4f || rt.rect.height < 4f) continue;
                    bool faded = false;
                    foreach (var group in panel.GetComponentsInParent<CanvasGroup>(false))
                        if (group != null && group.alpha < 0.05f) { faded = true; break; }
                    if (faded) continue;
                    var canvas = panel.GetComponentInParent<Canvas>();
                    if (canvas == null || !canvas.isActiveAndEnabled) continue;
                    return true;
                }
            }
            catch (System.Exception slip) { Plugin.Slip("[Flasks.Use]", slip); }
            return false;
        }

        private static void Purse()
        {
            try
            {
                var ud = Controllers.User;
                if (ud == null) return;
                var cash = ud.Cash;
                float now = cash.Gold + cash.Talls;
                if (_purse < 0f) { _purse = now; return; }
                bool spent = now < _purse - 0.001f;
                _purse = now;
                if (!spent || RealTime.Now - _purseAt < 3f) return;
                _purseAt = RealTime.Now;
                RequestScanNow();
                Plugin.Trace("[flasks] money decreased: recounting stock");
            }
            catch (System.Exception slip) { Plugin.Slip("[Flasks.Use]", slip); }
        }

        private static void Forget()
        {
            _scanOk = false;
            _scanAt = -999f;
            _nextScan = 0f;
            System.Array.Clear(Checked, 0, Rows);
        }

        internal static void Reset()
        {
            for (int row = 0; row < Rows; row++) Left[row] = -1;
            System.Array.Clear(Resolved, 0, Rows);
            lock (Scanned) { Scanned.Clear(); ScannedInv.Clear(); GotTabs.Clear(); }
            _seen = 0;
            _scanFull = false;
            _purse = -1f;
            _urgent = true;
            Forget();
        }

        private static IEnumerator RefreshRoutine()
        {
            if (!Connected())
            {
                Plugin.Trace("[flasks] scan: no server connection");
                yield break;
            }
            yield return Plugin.Instance.StartCoroutine(EnsureScan(0f));
            yield return Plugin.Instance.StartCoroutine(NameConsumables());
            ResolveWishes();
            UpdateCounts();
        }

        internal static void Use(int row) => Use(row, null);

        internal static void Use(int row, System.Action<int, bool> done)
        {
            if (Plugin.Instance == null || row < 0 || row >= Rows) return;
            if (RowBusy[row])
            {
                Tell(Titles[row] + ": press skipped - previous drinking still in progress " + (RealTime.Now - RowSince[row]).ToString("0.0") + " s");
                return;
            }
            if (!Shown(row))
            {
                Tell(Titles[row] + ": press skipped - no flask chosen for this button in settings");
                return;
            }
            Plugin.Instance.StartCoroutine(UseRoutine(row, -1, done));
        }

        private static bool On(ConfigEntry<bool> cfg) => cfg != null && cfg.Value;

        internal static bool AnyVital()
        {
            foreach (var one in Plugin.CfgVitalAfterFight) if (On(one)) return true;
            return false;
        }

        internal static void FightResult()
        {
            _resultIn = true;
            _freshIn = false;
        }

        internal static void Numbers()
        {
            if (_resultIn) _freshIn = true;
        }

        private static void Refill()
        {
            if (Plugin.Instance == null || _refilling) return;
            if (!AnyVital() && !On(Plugin.CfgChargesAfterFight)) return;
            Plugin.Instance.StartCoroutine(RefillRoutine());
        }

        private static IEnumerator RefillRoutine()
        {
            _refilling = true;
            var lines = new List<string>();
            var found = new string[Rows];
            var full = new List<string>();
            int pending = 0;
            try
            {
                for (int row = 0; row < Rows; row++)
                {
                    if (!On(row < 3 ? Plugin.CfgVitalAfterFight[row] : Plugin.CfgChargesAfterFight)) continue;
                    if (RefillDone[row]) continue;
                    if (SideButtons.InCombat()) break;
                    if (!Gauge(row, out int cur, out int max) || cur >= max)
                    {
                        full.Add(Titles[row] + (max > 0 ? " " + cur + " / " + max : " no gauge"));
                        continue;
                    }
                    RefillDone[row] = true;
                    string title = Lang.T(Titles[row]);
                    if (!Shown(row))
                    {
                        if (Id(row) < 0) continue;
                        lines.Add(row < 3
                            ? Lang.F("{0}: банка не выбрана — щёлкни по банке на боковой панели.", title)
                            : Lang.F("{0}: заряд не выбран — щёлкни по заряду на боковой панели.", title));
                        Tell("after fight: no flask chosen for " + Titles[row]);
                        continue;
                    }
                    if (RowBusy[row]) continue;
                    Tell("after fight: refilling " + Titles[row] + " from " + cur + " / " + max);
                    int at = row;
                    pending++;
                    Plugin.Instance.StartCoroutine(UseRoutine(row, 0, (drunk, empty) =>
                    {
                        pending--;
                        if (!empty) return;
                        found[at] = at < 3
                            ? (drunk > 0
                                ? Lang.F("{0}: банки кончились — выпито {1} шт.", title, drunk)
                                : Lang.F("{0}: банок в сумке нет.", title))
                            : (drunk > 0
                                ? Lang.F("{0}: заряды кончились — использовано {1} шт.", title, drunk)
                                : Lang.F("{0}: зарядов в сумке нет.", title));
                    }));
                }
                while (pending > 0) yield return null;
            }
            finally
            {
                _refilling = false;
                if (full.Count > 0 && !SideButtons.InCombat())
                {
                    if (RealTime.Now < _refillUntil) { _refillAt = RealTime.Now + RefillAgain; _recheck = true; }
                    else Plugin.Seldom("[flasks] after fight: still full by the deadline - " + string.Join(", ", full));
                }
                foreach (var one in found) if (one != null) lines.Add(one);
                if (lines.Count > 0) Notice.Show(Lang.T("Пополнение после боя") + System.Environment.NewLine + string.Join(System.Environment.NewLine, lines), 7f);
            }
        }

        private static void Tell(string text)
        {
            Plugin.Log?.LogInfo("[flasks] " + text);
            DiskJournal.Flush();
        }

        internal static int Remaining(int row) => row >= 0 && row < Rows && Thing(row) > 0 ? Left[row] : -1;

        private static IEnumerator UseRoutine(int row, int want, System.Action<int, bool> done)
        {
            int thingId = Thing(row);
            string title = Titles[row];
            int used = 0;
            bool ranOut = false;
            if (thingId <= 0 && Wish(row).Length == 0) { done?.Invoke(0, false); yield break; }
            for (int i = 0; i < Rows; i++)
                if (i != row && RowBusy[i] && thingId > 0 && RowThing[i] == thingId)
                { Say(row, Lang.F("{0}: этот предмет уже использует соседняя кнопка", Lang.T(title))); done?.Invoke(0, false); yield break; }

            RowBusy[row] = true;
            RowSince[row] = RealTime.Now;
            RowThing[row] = thingId;
            var clock = new Clock { Began = RealTime.Now };
            bool told = false;
            bool counted = false;
            try
            {
                if (SideButtons.InCombat()) { Say(row, row < 3 ? Lang.F("{0}: в бою эти банки не пьются", Lang.T(title)) : Lang.F("{0}: в бою эти заряды не используются", Lang.T(title))); yield break; }
                if (!Connected()) { Say(row, Lang.F("{0}: нет соединения", Lang.T(title))); yield break; }

                Step(row, "…");
                bool cached = RealTime.Now - _scanAt <= CacheAge;
                float scannedAt = _scanAt;
                yield return Plugin.Instance.StartCoroutine(EnsureScan(CacheAge));
                if (_scanAt != scannedAt) UpdateCounts();
                if (thingId <= 0)
                {
                    yield return Plugin.Instance.StartCoroutine(NameConsumables());
                    ResolveWishes();
                    thingId = Thing(row);
                    RowThing[row] = thingId;
                    if (thingId <= 0)
                    { Say(row, Lang.F("{0}: «{1}» в сумке не найдено", Lang.T(title), Wish(row))); ranOut = true; yield break; }
                }
                var stacks = Stacks(thingId);

                if (stacks.Count == 0 && cached)
                {
                    cached = false;
                    Step(row, Lang.T("смотрю сумку"));
                    yield return Plugin.Instance.StartCoroutine(EnsureScan(0f));
                    stacks = Stacks(thingId);
                    UpdateCounts();
                }
                if (stacks.Count == 0)
                {
                    Say(row, _seen == 0 && !_scanFull
                        ? Lang.F("{0}: сумка ещё не пришла, попробуй через пару секунд", Lang.T(title))
                        : Lang.F("{0}: предмета id {1} в сумке нет", Lang.T(title), thingId));
                    ranOut = _seen != 0 || _scanFull;
                    yield break;
                }

                float pause = Pause;
                bool wantFill = want <= 0;

                int cur = 0, max = 0;
                bool known = Gauge(row, out cur, out max);
                bool fill = wantFill && known;
                int count = !wantFill ? Mathf.Max(1, want) : fill ? FillLimit : Batch;
                if (known && cur >= max) { Say(row, Lang.F("{0}: уже полное — {1} / {2}", Lang.T(title), cur, max)); yield break; }

                int si = 0, q = 0;
                bool stopped = false, rescanned = false;
                int startCur = cur;
                clock.From = RealTime.Now;
                counted = true;

                while (used < count && !stopped)
                {
                    if (si >= stacks.Count)
                    {
                        if (rescanned || (fill && cur >= max)) break;
                        rescanned = true;
                        cached = false;
                        Step(row, Lang.T("смотрю сумку"));
                        yield return Plugin.Instance.StartCoroutine(EnsureScan(0f));
                        stacks = Stacks(thingId);
                        UpdateCounts();
                        si = 0; q = 0;
                        if (stacks.Count == 0) break;
                        continue;
                    }
                    var st = stacks[si];
                    if (q >= st.Qty) { si++; q = 0; continue; }
                    q++;

                    Await(st.Inv, thingId);
                    if (!Send(new ContextActionRequest(st.Inv, BtnUse, WinInventory, st.Tab, 1)))
                    { Say(row, Lang.F("{0}: нет соединения", Lang.T(title))); yield break; }

                    bool ok = false, got = false;
                    string err = null;
                    int left = -1;
                    float wait = fill && used > 0 ? Quick : Answer;
                    float budget = wait, spent = 0f, last = RealTime.Now;
                    while (!(got = Take(st.Inv, out ok, out err, out left)) && budget > 0f && spent < Answer * 5f)
                    {
                        yield return null;
                        float now = RealTime.Now;
                        if (Flowing()) budget -= now - last;
                        spent += now - last;
                        last = now;
                    }
                    Unawait(st.Inv);
                    if (got) clock.Reply(spent);

                    if (!got && fill && used > 0)
                    {
                        float until = RealTime.Now + 1f;
                        while (RealTime.Now < until && !(Gauge(row, out cur, out max) && cur >= max))
                            yield return null;
                        if (Gauge(row, out cur, out max) && cur >= max)
                        {
                            clock.Silent();
                            Say(row, Lang.F("{0}: до полного — {1} шт. ({2} / {3})", Lang.T(title), used, cur, max));
                            yield break;
                        }
                    }

                    if (!got || !ok)
                    {
                        if (!rescanned && (!got || (used == 0 && cached)))
                        {
                            rescanned = true;
                            cached = false;
                            Step(row, Lang.T("смотрю сумку"));
                            yield return Plugin.Instance.StartCoroutine(EnsureScan(0f));
                            stacks = Stacks(thingId);
                            UpdateCounts();
                            si = 0; q = 0;
                            if (fill && Gauge(row, out cur, out max) && cur >= max)
                            {
                                Say(row, Lang.F("{0}: до полного — {1} шт. ({2} / {3})", Lang.T(title), used, cur, max));
                                yield break;
                            }
                            continue;
                        }
                        stopped = true;
                        string why = !got ? Lang.T("сервер не ответил")
                                   : string.IsNullOrEmpty(err) ? Lang.T("дальше сервер не даёт, похоже уже полное") : Lang.Game(err);
                        Say(row, Lang.F("{0}: использовано {1}, {2}", Lang.T(title), used, why));
                        Plugin.Log?.LogInfo("[flasks] " + title + ": drunk " + used + ", stop - " + why
                            + (got ? "" : " (waited " + spent.ToString("0.0") + " s, of which with open queue " + (wait - budget).ToString("0.0") + ")")
                            + ", entry " + st.Inv + ", item " + thingId + ", was " + startCur + " / " + max);
                        DiskJournal.Flush();
                        told = true;
                        break;
                    }

                    used++;
                    if (left >= 0 && stacks.Count == 1) Left[row] = left;
                    else if (Left[row] > 0) Left[row]--;
                    Step(row, fill ? used.ToString() : used + " / " + count);

                    if (fill)
                    {
                        float barFrom = RealTime.Now;
                        float w = barFrom + 1.5f;
                        int c2 = cur, m2 = max;
                        bool moved = false;
                        while (RealTime.Now < w)
                        {
                            if (Gauge(row, out c2, out m2) && c2 != cur) { moved = true; break; }
                            yield return null;
                        }
                        clock.Bar(moved, RealTime.Now - barFrom);
                        cur = c2; max = m2;
                        if (cur >= max)
                        {
                            Say(row, Lang.F("{0}: до полного — {1} шт. ({2} / {3})", Lang.T(title), used, cur, max));
                            yield break;
                        }
                    }

                    if (used < count && !fill) yield return Wait(Random.Range(pause * 0.8f, pause * 1.2f));
                }

                if (!stopped)
                {
                    ranOut = used < count;
                    Say(row, fill
                        ? Lang.F("{0}: использовано {1} шт., предметы кончились ({2} / {3})", Lang.T(title), used, cur, max)
                        : Lang.F("{0}: использовано {1} шт.", Lang.T(title), used) + (used < count ? Lang.T(", предметы кончились") : ""));
                    if (fill && cur < max)
                        Plugin.Log?.LogInfo("[flasks] " + title + ": drunk " + used + ", not enough to fill - none left in bag, was "
                            + startCur + ", now " + cur + " / " + max + ", item " + thingId);
                    DiskJournal.Flush();
                }
            }
            finally
            {
                Unawaited(thingId);
                RowBusy[row] = false;
                RowMsg[row] = null;
                _nextScan = RealTime.Now + 2f;
                if (counted && used > 0) clock.Say(title, used, row);
                else if (!told && StatusRow == row && !string.IsNullOrEmpty(Status)) Tell("not drunk - " + Status);
                done?.Invoke(used, ranOut);
            }
        }

        private sealed class Clock
        {
            internal float Began, From;
            private int _replies, _bars, _missed;
            private float _replySum, _replyWorst, _barSum, _barWorst;

            internal void Reply(float seconds)
            {
                _replies++;
                _replySum += seconds;
                if (seconds > _replyWorst) _replyWorst = seconds;
            }

            private int _silent;

            internal void Silent() => _silent++;

            internal void Bar(bool moved, float seconds)
            {
                if (!moved) { _missed++; return; }
                _bars++;
                _barSum += seconds;
                if (seconds > _barWorst) _barWorst = seconds;
            }

            internal void Say(string title, int used, int row)
            {
                float now = RealTime.Now;
                var line = new System.Text.StringBuilder();
                line.Append("[flasks] timing: ").Append(title).Append(" - drunk ").Append(used)
                    .Append(" in ").Append((now - From).ToString("0.00")).Append(" s");
                if (From - Began > 0.05f) line.Append(" (+ ").Append((From - Began).ToString("0.00")).Append(" s on bag before the first)");
                if (_replies > 0)
                    line.Append(", server reply ").Append((_replySum / _replies).ToString("0.00"))
                        .Append(" s, worst ").Append(_replyWorst.ToString("0.00"));
                if (_bars > 0)
                    line.Append(", bar ").Append((_barSum / _bars).ToString("0.00"))
                        .Append(" s, worst ").Append(_barWorst.ToString("0.00"));
                if (_missed > 0) line.Append(", bar did not move within 1.5 s: ").Append(_missed).Append(" times");
                if (_silent > 0) line.Append(", server stayed silent on the extra flask - already full");
                if (Gauge(row, out int cur, out int max)) line.Append(", result ").Append(cur).Append(" / ").Append(max);
                Plugin.Log?.LogInfo(line.ToString());
                DiskJournal.Flush();
            }
        }
    }
}
