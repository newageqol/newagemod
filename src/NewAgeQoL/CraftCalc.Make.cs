using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class CraftCalc
    {
        private static void Recount()
        {
            if (_recounting) { _again = true; return; }
            _recounting = true;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    _again = false;
                    Redraw();
                    if (!_again) break;
                }
            }
            finally { _recounting = false; }
        }

        private static void Redraw()
        {
            Save();
            if (_cart == null || _drops == null) return;
            int who = Friends.Mine();
            if (who != _snapWho)
            {
                BagSnap.Clear();
                _snapWho = who;
            }
            Prune();
            string cartShape = CartShape();
            if (!ReferenceEquals(_cart, _cartBuilt) || cartShape != _cartShape)
            {
                Clear(_cart);
                BinTabs();
                foreach (var line in Cart) CartRow(line);
                if (Cart.Count == 0) Note(_cart, global::NewAgeQoL.Lang.T("Пусто — выбери вещь и нажми «В корзину»"));
                FitCart();
                _cartBuilt = _cart;
                _cartShape = cartShape;
            }

            var drops = new Dictionary<int, long>();
            var tree = new Plot();
            Sum(drops, new Dictionary<int, long>(), null, tree);
            var order = new List<int>(drops.Keys);
            int ready = 0;
            foreach (int id in order)
                if (Mine(id) >= drops[id]) ready++;
            DropIds.Clear();
            var specs = new List<Spec>();
            bool wait = Cart.Count > 0 && BagWait();
            if (!wait && _flat) Flat(drops, specs);
            else if (!wait) Branch(tree, drops, specs);
            bool none = !wait && Cart.Count > 0 && drops.Count == 0;
            bool remark = !wait && order.Count > 0;
            string dropShape = (wait ? "w" : "") + DropShape(specs, none, remark);
            if (!ReferenceEquals(_drops, _dropsBuilt) || dropShape != _dropShape)
            {
                Clear(_drops);
                Shown.Clear();
                _remark = null;
                foreach (var spec in specs)
                {
                    if (spec.Apart) Spacer(_drops, 8f);
                    Shown.Add(BuildDrop(spec));
                }
                if (wait) Note(_drops, global::NewAgeQoL.Lang.T("Читаю инвентарь…"));
                if (none) Note(_drops, global::NewAgeQoL.Lang.T("Дропа не нужно"));
                if (remark)
                {
                    Remark(_drops, "");
                    _remark = _drops.GetChild(_drops.childCount - 1).GetComponentInChildren<Text>(true);
                }
                _dropsBuilt = _drops;
                _dropShape = dropShape;
            }
            for (int i = 0; i < specs.Count && i < Shown.Count; i++) PaintDrop(Shown[i], specs[i]);
            if (_remark != null) _remark.text = StorageNote();
            if (_dropTitle != null)
                _dropTitle.text = !wait && order.Count > 0
                    ? global::NewAgeQoL.Lang.F("Всего дропа · собрано {0} из {1}", ready, order.Count)
                    : global::NewAgeQoL.Lang.T("Всего дропа");
            PaintFlat();
            MakeLook();
            _ownedSaid = OwnedKey();
            Icons();
        }

        private static RectTransform _cartBuilt;
        private static RectTransform _dropsBuilt;
        private static string _cartShape;
        private static string _dropShape;
        private static Text _remark;
        private static int _snapWho;

        private static bool BagWait() => !Flasks.HasBag && Time.unscaledTime - _openedAt < 6f;

        private static string CartShape()
        {
            var key = new StringBuilder(Dump());
            foreach (var line in Cart)
            {
                int index;
                key.Append('|').Append(line.Id).Append(':').Append(Variants.TryGetValue(line.Id, out index) ? index : -1);
            }
            return key.ToString();
        }

        private static string DropShape(List<Spec> specs, bool none, bool remark)
        {
            var key = new StringBuilder(none ? "n" : "-").Append(remark ? "r" : "-").Append(_flat ? "f" : "t");
            foreach (var spec in specs)
                key.Append('|').Append(spec.Id).Append(':').Append(spec.Depth).Append(spec.Tree != null ? "p" : "").Append(spec.Apart ? "g" : "");
            return key.ToString();
        }

        private static float Sum(Dictionary<int, long> drops, Dictionary<int, long> made, List<int> order, Plot tree = null)
        {
            var demand = new Dictionary<int, long>();
            foreach (var line in Cart)
            {
                var recipe = Owned(line.Id);
                Add(demand, line.Id, (long)line.Count * Math.Max(1, recipe != null ? recipe.ResultCount : 1));
            }
            var edges = new Dictionary<int, List<int>>();
            var feeds = new Dictionary<int, int>();
            var reach = new List<int>(demand.Keys);
            var seen = new HashSet<int>(reach);
            var roots = new HashSet<int>(reach);
            if (tree != null) tree.Roots.UnionWith(roots);
            for (int i = 0; i < reach.Count; i++)
            {
                int thing = reach[i];
                if (!roots.Contains(thing) && !Crafted(thing)) continue;
                var recipe = Owned(thing);
                if (recipe == null) continue;
                var next = new List<int>();
                foreach (var part in recipe.Parts)
                {
                    if (part.Id == thing) continue;
                    next.Add(part.Id);
                    int n;
                    feeds[part.Id] = feeds.TryGetValue(part.Id, out n) ? n + 1 : 1;
                    if (seen.Add(part.Id)) reach.Add(part.Id);
                }
                edges[thing] = next;
            }

            var queue = new Queue<int>();
            foreach (int thing in reach)
                if (!feeds.ContainsKey(thing)) queue.Enqueue(thing);
            var done = new HashSet<int>();
            float price = 0f;
            while (true)
            {
                if (queue.Count == 0)
                {
                    foreach (int thing in reach)
                        if (!done.Contains(thing)) { queue.Enqueue(thing); break; }
                    if (queue.Count == 0) break;
                }
                int one = queue.Dequeue();
                if (!done.Add(one)) continue;
                long need;
                demand.TryGetValue(one, out need);
                List<int> next;
                if (!edges.TryGetValue(one, out next))
                {
                    if (need > 0) Add(drops, one, need);
                    continue;
                }
                if (tree != null && !roots.Contains(one)) tree.Want[one] = need;
                if (need > 0 && !roots.Contains(one))
                {
                    long stock = Math.Min(need, Mine(one));
                    if (stock > 0)
                    {
                        Add(drops, one, stock);
                        need -= stock;
                    }
                }
                var recipe = Owned(one);
                long runs = need <= 0 ? 0 : (need + Math.Max(1, recipe.ResultCount) - 1) / Math.Max(1, recipe.ResultCount);
                if (runs > 0)
                {
                    Add(made, one, runs);
                    if (tree != null) tree.Made[one] = runs;
                    if (order != null && !order.Contains(one)) order.Add(one);
                    price += runs * Price(recipe);
                    foreach (var part in recipe.Parts)
                    {
                        long more = part.Count * runs;
                        if (tree != null && part.Id != one) tree.Kid(one, part.Id, more);
                        if (part.Id == one || done.Contains(part.Id)) Add(drops, part.Id, more);
                        else Add(demand, part.Id, more);
                    }
                }
                foreach (int part in next)
                {
                    if (--feeds[part] == 0 && !done.Contains(part)) queue.Enqueue(part);
                }
            }
            return price;
        }

        private sealed class Stage
        {
            internal Recipe Recipe;
            internal long Runs;
        }

        private static List<Stage> Plan(Dictionary<int, long> need)
        {
            var drops = new Dictionary<int, long>();
            var made = new Dictionary<int, long>();
            var order = new List<int>();
            Sum(drops, made, order);
            var steps = new List<Stage>();
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var recipe = Owned(order[i]);
                long runs;
                if (recipe == null || !made.TryGetValue(order[i], out runs) || runs <= 0) continue;
                steps.Add(new Stage { Recipe = recipe, Runs = runs });
            }
            foreach (var pair in drops) Add(need, pair.Key, pair.Value);
            foreach (var step in steps)
            {
                long had;
                if (!need.TryGetValue(step.Recipe.Id, out had) || had < 1) need[step.Recipe.Id] = 1;
            }
            return steps;
        }

        private static Recipe Owned(int thing)
        {
            var chosen = Variant(thing);
            if (chosen == null || Bag(chosen.Id) > 0) return chosen;
            var list = RecipeData.Making(thing);
            var kept = default(Recipe);
            foreach (var one in list)
            {
                if (Bag(one.Id) > 0) return one;
                if (kept == null && Storage.QtyOf(one.Id) > 0) kept = one;
            }
            if (Storage.QtyOf(chosen.Id) > 0) return chosen;
            if (kept != null) return kept;
            int craft = Trades.Craft;
            if (craft != 0 && chosen.Profession != craft)
                foreach (var one in list)
                    if (one.Profession == craft) return one;
            return chosen;
        }

        private static long Reach(int id, bool box) => Bag(id) + (box ? Storage.QtyOf(id) : 0);

        private static List<string> Lacks(Dictionary<int, long> need, Func<int, long> have)
        {
            var list = new List<string>();
            foreach (var pair in need)
            {
                long mine = have(pair.Key);
                if (mine >= pair.Value) continue;
                var recipe = RecipeOf(pair.Key);
                list.Add(recipe != null
                    ? global::NewAgeQoL.Lang.F("нет рецепта: {0}", global::NewAgeQoL.Lang.Game(RecipeData.Title(recipe)))
                    : global::NewAgeQoL.Lang.F("{0}: не хватает {1}", global::NewAgeQoL.Lang.Game(RecipeData.ThingName(pair.Key)), pair.Value - mine));
            }
            return list;
        }

        private static List<string> Skills(List<Stage> steps)
        {
            var want = new Dictionary<int, int>();
            foreach (var step in steps)
            {
                int had;
                if (!want.TryGetValue(step.Recipe.Profession, out had) || had < step.Recipe.Skill) want[step.Recipe.Profession] = step.Recipe.Skill;
            }
            var list = new List<string>();
            foreach (var pair in want)
            {
                int level = Trades.PointsOf(pair.Key);
                if (level < 0 || level >= pair.Value) continue;
                list.Add(global::NewAgeQoL.Lang.F("{0}: нужно {1}, у вас {2}", RecipeData.Profession(pair.Key), pair.Value, level));
            }
            return list;
        }

        private static List<string> Kept(Dictionary<int, long> need)
        {
            var list = new List<string>();
            foreach (var pair in need)
            {
                long bag = Bag(pair.Key);
                if (bag >= pair.Value) continue;
                long take = Math.Min(pair.Value - bag, Storage.QtyOf(pair.Key));
                if (take <= 0) continue;
                list.Add(global::NewAgeQoL.Lang.F("{0} — {1}", Called(pair.Key), take));
            }
            return list;
        }

        private static Recipe RecipeOf(int id) => RecipeData.Thing(id) != null ? null : RecipeData.Recipes.Find(r => r.Id == id);

        private static string Called(int id)
        {
            var recipe = RecipeOf(id);
            return recipe != null
                ? global::NewAgeQoL.Lang.F("рецепт «{0}»", global::NewAgeQoL.Lang.Game(RecipeData.Title(recipe)))
                : global::NewAgeQoL.Lang.Game(RecipeData.ThingName(id));
        }

        private static string Lines(List<string> list, int most, string gap)
        {
            string text = string.Join(gap, list.GetRange(0, Math.Min(list.Count, most)).ToArray());
            return list.Count > most ? text + gap + "…" : text;
        }

        private static bool CanMake(out string why)
        {
            if (_making) { why = _makeState; return false; }
            if (Cart.Count == 0) { why = global::NewAgeQoL.Lang.T("Корзина пуста"); return false; }
            if (BagWait()) { why = global::NewAgeQoL.Lang.T("Читаю инвентарь…"); return false; }
            var need = new Dictionary<int, long>();
            var steps = Plan(need);
            if (steps.Count == 0) { why = global::NewAgeQoL.Lang.T("В корзине нечего крафтить"); return false; }
            bool box = Artifacts.NearStorage();
            var lacks = Skills(steps);
            lacks.AddRange(Lacks(need, id => Reach(id, true)));
            var kept = box ? new List<string>() : Kept(need);
            if (lacks.Count > 0 || kept.Count > 0)
            {
                var text = new StringBuilder();
                if (lacks.Count > 0) text.Append(global::NewAgeQoL.Lang.T("Не хватает:")).Append('\n').Append(Lines(lacks, 12, "\n"));
                if (kept.Count > 0)
                {
                    if (text.Length > 0) text.Append("\n\n");
                    text.Append(global::NewAgeQoL.Lang.T("Не хватает в сумке (лежит в хранилище):")).Append('\n').Append(Lines(kept, 12, "\n"));
                    text.Append('\n').Append(lacks.Count == 0
                        ? global::NewAgeQoL.Lang.T("Подойдите к хранилищу: мод сам достанет и скрафтит.")
                        : global::NewAgeQoL.Lang.T("Подойдите к хранилищу: мод сам достанет это из него."));
                }
                why = text.ToString();
                return false;
            }
            why = global::NewAgeQoL.Lang.F("Всё есть, шагов крафта: {0}", steps.Count);
            if (box) why += "\n" + global::NewAgeQoL.Lang.T("Чего нет в инвентаре, мод сначала достанет из хранилища.");
            return true;
        }

        private static string MakeNote()
        {
            string why;
            CanMake(out why);
            return why;
        }

        private static void MakeLook()
        {
            RecipeIds.Clear();
            foreach (var step in Plan(new Dictionary<int, long>()))
                if (!RecipeIds.Contains(step.Recipe.Id)) RecipeIds.Add(step.Recipe.Id);
            if (_make == null) return;
            string why;
            bool can = CanMake(out why);
            var button = _make.GetComponent<Button>();
            if (button != null) button.interactable = can;
            var back = _make.GetComponent<Image>();
            if (back != null) back.color = can ? WardrobeLook.Mix(WardrobeLook.Good, WardrobeLook.Field, 0.25f) : WardrobeLook.Button;
            var edge = _make.GetComponent<Outline>();
            if (edge != null) edge.effectColor = can ? WardrobeLook.Good : WardrobeLook.Faint;
            var label = _make.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = _making ? global::NewAgeQoL.Lang.T("Крафт…") : global::NewAgeQoL.Lang.T("Скрафтить");
                label.color = can ? WardrobeLook.OnAccent : WardrobeLook.Label;
            }
        }

        private static void Make()
        {
            if (_making || Plugin.Instance == null) return;
            string why;
            if (!CanMake(out why)) { Tell(why, false); return; }
            if (Artifacts.Busy) { Tell(global::NewAgeQoL.Lang.T("Мод сейчас занят вещами, попробуйте через пару секунд"), false); return; }
            var need = new Dictionary<int, long>();
            var steps = Plan(need);
            Plugin.Instance.StartCoroutine(Making(steps, need, _bin + 1));
        }

        private static void Tell(string text, bool ok)
        {
            Plugin.Trace("[craft] make: " + text);
            try
            {
                if (ok) AirMessageScript.ShowSuccessNotification(text);
                else AirMessageScript.ShowErrorNotification(text);
            }
            catch (System.Exception slip) { Plugin.Slip("[CraftCalc.Make]", slip); }
        }

        private static void State(string text)
        {
            _makeState = text;
            Plugin.Trace("[craft] make: " + text);
            try { AirMessageScript.ShowInformationNotification(text); } catch { }
            MakeLook();
        }

        private static long Count(List<Artifacts.Pile> piles, int id)
        {
            long sum = 0;
            foreach (var p in piles) if (p.ThingId == id) sum += p.Qty;
            return sum;
        }

        private static IEnumerator Pause(float seconds)
        {
            float t = 0f;
            while (t < seconds) { yield return null; t += Time.unscaledDeltaTime; }
        }

        private static IEnumerator Making(List<Stage> steps, Dictionary<int, long> need, int number)
        {
            _making = true;
            Artifacts.Busy = true;
            bool box = Artifacts.NearStorage();
            Plugin.Trace("[craft] make: cart " + number + ", steps " + steps.Count + ", at storage " + box);
            try
            {
                State(global::NewAgeQoL.Lang.T("Смотрю инвентарь…"));
                var bag = new List<Artifacts.Pile>();
                yield return Plugin.Instance.StartCoroutine(Artifacts.ReadPiles(false, bag));
                if (!Artifacts.ReadOk) { Tell(global::NewAgeQoL.Lang.T("Не удалось прочитать инвентарь"), false); yield break; }

                var takes = new List<KeyValuePair<Artifacts.Pile, int>>();
                var lacks = Lacks(need, id => Count(bag, id));
                if (lacks.Count > 0 && box)
                {
                    State(global::NewAgeQoL.Lang.T("Смотрю хранилище…"));
                    var kept = new List<Artifacts.Pile>();
                    yield return Plugin.Instance.StartCoroutine(Artifacts.ReadPiles(true, kept));
                    if (!Artifacts.ReadOk) { Tell(global::NewAgeQoL.Lang.T("Не удалось прочитать хранилище"), false); yield break; }
                    lacks = Lacks(need, id => Count(bag, id) + Count(kept, id));
                    if (lacks.Count == 0)
                        foreach (var pair in need)
                        {
                            long left = pair.Value - Count(bag, pair.Key);
                            foreach (var p in kept)
                            {
                                if (left <= 0) break;
                                if (p.ThingId != pair.Key) continue;
                                int qty = (int)Math.Min(p.Qty, left);
                                takes.Add(new KeyValuePair<Artifacts.Pile, int>(p, qty));
                                left -= qty;
                            }
                        }
                }
                if (lacks.Count > 0)
                {
                    Tell(global::NewAgeQoL.Lang.T("Не хватает:") + " " + Lines(lacks, 6, ", "), false);
                    yield break;
                }

                for (int i = 0; i < takes.Count; i++)
                {
                    var take = takes[i];
                    State(global::NewAgeQoL.Lang.F("Достаю из хранилища: {0} из {1}", i + 1, takes.Count));
                    yield return Plugin.Instance.StartCoroutine(Artifacts.Move(take.Key.Inv, false, take.Key.Tab, take.Value));
                    if (!Artifacts.Moved)
                    {
                        Tell(global::NewAgeQoL.Lang.F("Хранилище не отдало: {0} ({1})", Called(take.Key.ThingId), Artifacts.MoveError), false);
                        yield break;
                    }
                    yield return Pause(0.25f);
                }

                for (int i = 0; i < steps.Count; i++)
                {
                    var step = steps[i];
                    yield return Plugin.Instance.StartCoroutine(Artifacts.ReadPiles(false, bag));
                    if (!Artifacts.ReadOk) { Tell(global::NewAgeQoL.Lang.T("Не удалось прочитать инвентарь"), false); yield break; }
                    string name = global::NewAgeQoL.Lang.Game(RecipeData.ThingName(step.Recipe.Result));
                    var scroll = default(Artifacts.Pile);
                    foreach (var p in bag) if (p.ThingId == step.Recipe.Id) { scroll = p; break; }
                    if (scroll.Inv == 0)
                    {
                        Tell(global::NewAgeQoL.Lang.F("В инвентаре нет рецепта для «{0}»", name), false);
                        yield break;
                    }
                    var parts = new Dictionary<int, long>();
                    foreach (var one in step.Recipe.Parts) Add(parts, one.Id, (long)one.Count * step.Runs);
                    var missing = Lacks(parts, id => Count(bag, id));
                    if (missing.Count > 0)
                    {
                        Tell(global::NewAgeQoL.Lang.F("Для «{0}» не хватает: {1}", name, Lines(missing, 6, ", ")), false);
                        yield break;
                    }
                    int runs = (int)Math.Min(step.Runs, int.MaxValue);
                    State(global::NewAgeQoL.Lang.F("Крафт {0} из {1}: {2} ×{3}", i + 1, steps.Count, name, runs));
                    Listen();
                    yield return Plugin.Instance.StartCoroutine(Artifacts.Craft(scroll.Inv, scroll.Tab, runs));
                    if (!Artifacts.Moved)
                    {
                        Tell(global::NewAgeQoL.Lang.F("Сервер не дал скрафтить «{0}»: {1}", name, Artifacts.MoveError), false);
                        yield break;
                    }
                    yield return Pause(0.4f);
                }
                Tell(global::NewAgeQoL.Lang.F("Корзина {0}: крафт закончен", number), true);
            }
            finally
            {
                _making = false;
                _makeState = "";
                Artifacts.Busy = false;
                Flasks.RequestScanNow();
                Trades.AskCraft(true);
                if (box) Artifacts.RequestStorage();
                Recount();
            }
        }

        private static void Listen()
        {
            try { DependencyContainer.GetContainer()?.Resolve<ThingHintController>(); }
            catch (Exception slip) { Plugin.Slip("[CraftCalc.Listen]", slip); }
        }

        private static string Talls(string amount)
        {
            int whole;
            if (!int.TryParse(amount, NumberStyles.Integer, CultureInfo.InvariantCulture, out whole)) return global::NewAgeQoL.Lang.T("таллов");
            return Wardrobe.Plural(whole, global::NewAgeQoL.Lang.T("талл"), global::NewAgeQoL.Lang.T("талла"), global::NewAgeQoL.Lang.T("таллов"));
        }

        private static void Add(Dictionary<int, long> map, int id, long count)
        {
            long have;
            map[id] = map.TryGetValue(id, out have) ? have + count : count;
        }
    }
}
