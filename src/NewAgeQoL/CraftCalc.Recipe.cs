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
        private static void Head()
        {
            if (_head == null) return;
            Clear(_head);
            Prune();
            var recipe = Variant(_picked);
            if (recipe == null) return;
            var info = RecipeData.Thing(_picked);
            int rarity = info != null ? info.Rarity : recipe.ResultRarity;
            Icon(_head, recipe.ResultImage, 16f, 14f, 72f, rarity, _picked);
            var name = Say(_head, global::NewAgeQoL.Lang.Game(RecipeData.ThingName(_picked)), 19, FontStyle.Bold, WardrobeData.RarityColor(rarity), TextAnchor.MiddleLeft);
            Wardrobe.At(name.rectTransform, 100f, 14f, MidW - 116f, 28f);
            Fit(name, 12, 19);
            var kind = new List<string>();
            if (recipe.ResultCount > 1) kind.Add(global::NewAgeQoL.Lang.F("за один крафт {0} шт.", recipe.ResultCount));
            if (recipe.ResultLevel > 0) kind.Add(global::NewAgeQoL.Lang.F("уровень {0}", recipe.ResultLevel));
            string rare = WardrobeData.RarityName(rarity);
            if (!string.IsNullOrEmpty(rare)) kind.Add(rare);
            var sub = Say(_head, string.Join(" · ", kind.ToArray()), 13, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleLeft);
            Wardrobe.At(sub.rectTransform, 100f, 42f, MidW - 116f, 20f);

            var list = RecipeData.Making(_picked);
            string craft = global::NewAgeQoL.Lang.F("Нужно: {0} не ниже {1}", RecipeData.Profession(recipe.Profession), recipe.Skill);
            if (list.Count > 1)
            {
                Wardrobe.At((RectTransform)Wardrobe.Arrow(_head, "‹", () => Turn(-1)).transform, 100f, 66f, 30f, 26f);
                var field = Wardrobe.Box(_head, "variant", 134f, 66f, MidW - 116f - 68f, 26f, WardrobeLook.Field, 6);
                var text = Say(field, craft, 13, FontStyle.Bold, WardrobeLook.Bright, TextAnchor.MiddleCenter);
                OnlineWindow.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), new Vector2(-4f, 0f));
                Fit(text, 9, 13);
                Wardrobe.At((RectTransform)Wardrobe.Arrow(_head, "›", () => Turn(1)).transform, MidW - 16f - 30f, 66f, 30f, 26f);
            }
            else
            {
                var text = Say(_head, craft, 13, FontStyle.Bold, WardrobeLook.Bright, TextAnchor.MiddleLeft);
                Wardrobe.At(text.rectTransform, 100f, 66f, MidW - 116f, 26f);
            }

            var facts = Say(_head, global::NewAgeQoL.Lang.F("Шанс {0}% · цена крафта {1} {2} · {3}", recipe.Chance, recipe.Price, Talls(recipe.Price), global::NewAgeQoL.Lang.Game(recipe.Name)), 13, FontStyle.Normal, WardrobeLook.Faint, TextAnchor.MiddleLeft);
            Wardrobe.At(facts.rectTransform, 16f, 98f, MidW - 32f, 22f);
            Fit(facts, 9, 13);

            var label = Say(_head, global::NewAgeQoL.Lang.T("Крафтов"), 15, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleLeft);
            Wardrobe.At(label.rectTransform, 16f, 130f, 110f, 34f);
            Wardrobe.At((RectTransform)Wardrobe.Arrow(_head, "−", () => Qty(_qty - 1)).transform, 126f, 131f, 32f, 32f);
            _qtyField = Number(_head, _qty, value => Qty(value));
            Wardrobe.At((RectTransform)_qtyField.transform, 162f, 131f, 70f, 32f);
            Wardrobe.At((RectTransform)Wardrobe.Arrow(_head, "+", () => Qty(_qty + 1)).transform, 236f, 131f, 32f, 32f);
            Wardrobe.At(Wardrobe.GameButton(_head, global::NewAgeQoL.Lang.T("В корзину"), AddToCart, false), MidW - 16f - 170f, 128f, 170f, 38f);

            _note = Say(_head, "", 12, FontStyle.Normal, WardrobeLook.Faint, TextAnchor.MiddleLeft);
            Wardrobe.At(_note.rectTransform, 16f, 172f, MidW - 32f, 36f);
            _note.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fit(_note, 9, 13);
            Hint();
            Icons();
        }

        private static void Turn(int by)
        {
            var list = RecipeData.Making(_picked);
            if (list == null || list.Count < 2) return;
            int index = Math.Max(0, list.IndexOf(Variant(_picked)));
            Choose(_picked, list, ((index + by) % list.Count + list.Count) % list.Count);
            Head();
            Tree();
            Recount();
        }

        private static void Qty(int value)
        {
            _qty = Mathf.Clamp(value, 1, 99999);
            if (_qtyField != null) _qtyField.SetTextWithoutNotify(_qty.ToString());
            Hint();
            Tree();
        }

        private static string Output(int runs, Recipe recipe)
        {
            return global::NewAgeQoL.Lang.F("получится {0} шт.", (long)runs * Math.Max(1, recipe.ResultCount));
        }

        private static void Hint()
        {
            if (_note == null) return;
            var recipe = Variant(_picked);
            if (recipe != null && recipe.ResultCount > 1)
            {
                _note.text = global::NewAgeQoL.Lang.F("За один крафт получается {0} шт. — за {1} {2} {3}", recipe.ResultCount, _qty, Wardrobe.Plural(_qty, global::NewAgeQoL.Lang.T("крафт"), global::NewAgeQoL.Lang.T("крафта"), global::NewAgeQoL.Lang.T("крафтов")), Output(_qty, recipe));
                _note.color = WardrobeLook.Accent;
            }
            else
            {
                _note.text = global::NewAgeQoL.Lang.T("Нажми на крафтовый компонент, чтобы раскрыть, из чего он делается");
                _note.color = WardrobeLook.Faint;
            }
        }

        private static void Tree()
        {
            if (_tree == null) return;
            float keep = _treeScroll != null ? _treeScroll.verticalNormalizedPosition : 1f;
            Clear(_tree);
            Prune();
            Painted.Clear();
            var recipe = Drawn(_picked);
            if (recipe == null) return;
            var stack = new List<int> { _picked };
            Branch(recipe, _qty, 0, _picked.ToString(), stack);
            if (recipe.Parts.Count == 0) Note(_tree, global::NewAgeQoL.Lang.T("Сервер не назвал компонентов"));
            Icons();
            if (_treeScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_tree);
                _treeScroll.verticalNormalizedPosition = keep;
            }
        }

        private static void Branch(Recipe recipe, long runs, int depth, string path, List<int> stack)
        {
            foreach (var part in recipe.Parts)
            {
                long need = part.Count * runs;
                string key = path + "/" + part.Id;
                bool craftable = RecipeData.Making(part.Id) != null && !stack.Contains(part.Id) && depth < Deepest;
                bool open = craftable && Open.Contains(key);
                PartRow(part.Id, need, depth, key, craftable, open);
                if (!open) continue;
                var inner = Drawn(part.Id);
                stack.Add(part.Id);
                Branch(inner, Runs(need, inner), depth + 1, key, stack);
                stack.RemoveAt(stack.Count - 1);
            }
        }

        private static void PartRow(int id, long need, int depth, string key, bool craftable, bool open)
        {
            var info = RecipeData.Thing(id);
            int rarity = info != null ? info.Rarity : 0;
            RectTransform rt;
            if (craftable) rt = Clickable(_tree, "part" + id, 46f, () => Unfold(key));
            else rt = Plain(_tree, "part" + id, 46f);
            float x = 6f + depth * Indent;
            if (craftable)
            {
                var arrow = Say(rt, open ? "▾" : "▸", 16, FontStyle.Bold, WardrobeLook.Accent, TextAnchor.MiddleCenter);
                Wardrobe.At(arrow.rectTransform, x, 0f, 16f, 46f);
            }
            x += 18f;
            Icon(rt, info != null ? info.Image : null, x, 5f, 36f, rarity, id);
            float right = MidW - 16f - 8f;
            float countW = 110f;
            float nameW = right - countW - 6f - (x + 44f);
            var name = Say(rt, global::NewAgeQoL.Lang.Game(RecipeData.ThingName(id)), 14, FontStyle.Bold, WardrobeData.RarityColor(rarity), TextAnchor.MiddleLeft);
            Wardrobe.At(name.rectTransform, x + 44f, 3f, nameW, 22f);
            Fit(name, 9, 14);
            string sub = craftable ? (open ? global::NewAgeQoL.Lang.T("крафтится — нажми, чтобы свернуть") : global::NewAgeQoL.Lang.T("крафтится — нажми, чтобы увидеть состав")) : global::NewAgeQoL.Lang.T("дроп");
            if (craftable && RecipeData.Drops(id)) sub = open ? global::NewAgeQoL.Lang.T("дроп · можно и скрафтить — нажми, чтобы свернуть") : global::NewAgeQoL.Lang.F("дроп · можно и скрафтить: {0} — нажми, чтобы увидеть", Yield(id));
            if (info != null && info.Level > 0) sub = global::NewAgeQoL.Lang.F("ур. {0} · {1}", info.Level, sub);
            var line = Say(rt, sub, 12, FontStyle.Normal, craftable ? WardrobeLook.Good : WardrobeLook.Label, TextAnchor.MiddleLeft);
            Wardrobe.At(line.rectTransform, x + 44f, 24f, nameW, 18f);
            Fit(line, 9, 12);
            var count = Say(rt, "× " + need, 16, FontStyle.Bold, WardrobeLook.Bright, TextAnchor.MiddleRight);
            Wardrobe.At(count.rectTransform, right - countW, 0f, countW, 46f);
            count.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fit(count, 10, 16);
        }

        private static string Yield(int id)
        {
            var recipe = Drawn(id);
            if (recipe == null || recipe.Parts.Count == 0) return global::NewAgeQoL.Lang.T("есть рецепт");
            var main = recipe.Parts[0];
            foreach (var part in recipe.Parts)
                if (part.Count > main.Count) main = part;
            return global::NewAgeQoL.Lang.F("{0} × {1} → {2} шт.", main.Count, global::NewAgeQoL.Lang.Game(RecipeData.ThingName(main.Id)), Math.Max(1, recipe.ResultCount));
        }

        private static void Unfold(string key)
        {
            if (!Open.Remove(key)) Open.Add(key);
            Tree();
        }

        private static void AddToCart()
        {
            if (_picked == 0) return;
            var recipe = Variant(_picked);
            if (recipe == null) return;
            int kept = Several(_picked) ? recipe.Id : 0;
            foreach (var line in Cart)
            {
                if (line.Id != _picked) continue;
                var own = RecipeOf(line);
                if (own == null || own.Id != recipe.Id) continue;
                line.Recipe = kept;
                line.Count = Math.Min(line.Count + _qty, 99999);
                Recount();
                return;
            }
            Cart.Add(new Line { Id = _picked, Count = _qty, Recipe = kept });
            Recount();
        }

        private static void ClearCart()
        {
            if (Empty(Bins[_bin]) && Bins.Count > 1)
            {
                Bins.RemoveAt(_bin);
                if (_bin >= Bins.Count) _bin = Bins.Count - 1;
                Plugin.Trace("[craft] cart removed, left " + Bins.Count);
                Recount();
                return;
            }
            Cart.Clear();
            Recount();
        }

        private static void Drop()
        {
            foreach (var bin in Bins) bin.Lines.RemoveAll(line => RecipeData.Making(line.Id) == null);
        }

        private static bool Empty(Bin bin) => bin.Lines.Count == 0;

        private static void Switch(int index)
        {
            if (index < 0 || index >= Bins.Count || index == _bin) return;
            _bin = index;
            Recount();
        }

        private static void NewBin()
        {
            for (int i = 0; i < Bins.Count; i++)
                if (Empty(Bins[i])) { _bin = i; Recount(); return; }
            if (Bins.Count >= MostBins) return;
            Bins.Add(new Bin());
            _bin = Bins.Count - 1;
            Plugin.Trace("[craft] new cart " + Bins.Count);
            Recount();
        }

        private static void BinTabs()
        {
            if (_bins == null) return;
            Clear(_bins);
            const float gap = 4f;
            float wide = Mathf.Min(BinH, (CartW - 16f - gap * MostBins) / (MostBins + 1));
            for (int i = 0; i < Bins.Count; i++)
            {
                int index = i;
                var bin = Bins[i];
                bool on = i == _bin;
                bool full = bin.Lines.Count > 0;
                var tab = Wardrobe.Arrow(_bins, "", () => Switch(index));
                var rt = (RectTransform)tab.transform;
                Wardrobe.At(rt, i * (wide + gap), 0f, wide, BinH);
                tab.GetComponent<Image>().color = on ? WardrobeLook.Accent : WardrobeLook.Button;
                if (full)
                {
                    int first = bin.Lines[0].Id;
                    var info = RecipeData.Thing(first);
                    var recipe = RecipeOf(bin.Lines[0]);
                    string image = info != null && !string.IsNullOrEmpty(info.Image) ? info.Image : recipe != null ? recipe.ResultImage : null;
                    int rarity = info != null ? info.Rarity : recipe != null ? recipe.ResultRarity : 0;
                    float side = Mathf.Min(wide, BinH) - 6f;
                    Icon(rt, image, (wide - side) / 2f, (BinH - side) / 2f, side, rarity, first);
                }
            }
            if (Bins.Count < MostBins)
            {
                var add = Wardrobe.Arrow(_bins, "+", NewBin);
                Wardrobe.At((RectTransform)add.transform, Bins.Count * (wide + gap), 0f, wide, BinH);
            }
            if (_cartTitle != null)
                _cartTitle.text = Bins.Count > 1
                    ? global::NewAgeQoL.Lang.F("Корзина {0}", _bin + 1)
                    : global::NewAgeQoL.Lang.T("Корзина");
            if (_clear != null)
            {
                var label = _clear.GetComponentInChildren<Text>(true);
                if (label != null)
                    label.text = Empty(Bins[_bin]) && Bins.Count > 1
                        ? global::NewAgeQoL.Lang.T("Убрать")
                        : global::NewAgeQoL.Lang.T("Очистить");
            }
        }
    }
}
