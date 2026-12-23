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
        private static void CartRow(Line line)
        {
            var info = RecipeData.Thing(line.Id);
            var recipe = RecipeOf(line);
            int rarity = info != null ? info.Rarity : recipe != null ? recipe.ResultRarity : 0;
            int thing = line.Id;
            var rt = Clickable(_cart, "cart" + thing, 30f, () => Look(line));
            Icon(rt, info != null && !string.IsNullOrEmpty(info.Image) ? info.Image : recipe != null ? recipe.ResultImage : null, 4f, 2f, 26f, rarity, thing);
            float w = CartW - 16f;
            var notes = new List<string>();
            if (recipe != null && Several(thing)) notes.Add(global::NewAgeQoL.Lang.F("нужно: {0} {1}", RecipeData.Profession(recipe.Profession), recipe.Skill));
            if (recipe != null && recipe.ResultCount > 1) notes.Add(Output(line.Count, recipe));
            bool noted = notes.Count > 0;
            var name = Say(rt, global::NewAgeQoL.Lang.Game(RecipeData.ThingName(thing)), 13, FontStyle.Bold, WardrobeData.RarityColor(rarity), TextAnchor.MiddleLeft);
            float nameW = w - 36f - 142f;
            Wardrobe.At(name.rectTransform, 36f, noted ? 1f : 0f, nameW, noted ? 16f : 30f);
            Fit(name, 9, 13);
            if (noted)
            {
                var sub = Say(rt, string.Join(" · ", notes.ToArray()), 10, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleLeft);
                Wardrobe.At(sub.rectTransform, 36f, 16f, nameW, 13f);
                Fit(sub, 8, 10);
            }
            Wardrobe.At((RectTransform)Small(Wardrobe.Arrow(rt, "−", () => Change(line, -1))).transform, w - 136f, 4f, 22f, 22f);
            var field = Number(rt, line.Count, value =>
            {
                line.Count = value;
                Recount();
            });
            Wardrobe.At((RectTransform)field.transform, w - 111f, 3f, 52f, 24f);
            Wardrobe.At((RectTransform)Small(Wardrobe.Arrow(rt, "+", () => Change(line, 1))).transform, w - 56f, 4f, 22f, 22f);
            var drop = Small(Wardrobe.Arrow(rt, "×", () => Remove(line)));
            Wardrobe.At((RectTransform)drop.transform, w - 28f, 4f, 22f, 22f);
            drop.GetComponent<Image>().color = WardrobeLook.Danger;
            foreach (var label in drop.GetComponentsInChildren<Text>(true)) label.color = WardrobeLook.DangerText;
        }

        private static void Look(Line line)
        {
            var list = RecipeData.Making(line.Id);
            var recipe = RecipeOf(line);
            int index = list != null && recipe != null ? list.IndexOf(recipe) : -1;
            if (index >= 0 && list.Count > 1 && Variant(line.Id) != recipe)
            {
                Choose(line.Id, list, index);
                Recount();
            }
            Pick(line.Id, false);
        }

        private static Button Small(Button button)
        {
            foreach (var label in button.GetComponentsInChildren<Text>(true))
            {
                label.fontSize = 15;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            return button;
        }

        private static InputField Number(RectTransform host, int value, Action<int> done)
        {
            var field = OnlineWindow.MakeInput(host, 60f, "");
            WardrobeLook.Style(field);
            field.contentType = InputField.ContentType.Custom;
            field.characterValidation = InputField.CharacterValidation.None;
            field.onValidateInput = (text, index, c) => c >= '0' && c <= '9' ? c : '\0';
            field.characterLimit = 5;
            field.textComponent.alignment = TextAnchor.MiddleCenter;
            field.textComponent.fontSize = 13;
            foreach (var label in field.GetComponentsInChildren<Text>(true))
            {
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            field.SetTextWithoutNotify(value.ToString());
            field.onEndEdit.AddListener(text =>
            {
                int typed;
                if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out typed) || typed < 1) typed = value;
                typed = Mathf.Clamp(typed, 1, 99999);
                field.SetTextWithoutNotify(typed.ToString());
                done(typed);
            });
            return field;
        }

        private static void Change(Line line, int by)
        {
            line.Count = Mathf.Clamp(line.Count + by, 1, 99999);
            Recount();
        }

        private static void Remove(Line line)
        {
            Cart.Remove(line);
            Recount();
        }

        private sealed class DropView
        {
            internal int Id;
            internal int Depth;
            internal bool Part;
            internal float Gap;
            internal float NameW;
            internal Image Back;
            internal Text Name;
            internal Text Sub;
            internal Text Amount;
            internal Text Rest;
        }

        private static DropView BuildDrop(Spec spec)
        {
            int id = spec.Id;
            var info = RecipeData.Thing(id);
            int rarity = info != null ? info.Rarity : 0;
            var view = new DropView { Id = id, Depth = spec.Depth, Part = spec.Tree != null, Gap = spec.Depth * 18f };
            var rt = Plain(_drops, "drop" + id, 30f);
            view.Back = rt.GetComponent<Image>();
            float w = CartW - 16f;
            view.NameW = w - 34f - 156f - view.Gap;

            Icon(rt, info != null ? info.Image : null, 4f + view.Gap, 3f, 24f, rarity, id);
            view.Name = Say(rt, global::NewAgeQoL.Lang.Game(RecipeData.ThingName(id)), 13, view.Part ? FontStyle.Bold : FontStyle.Normal, WardrobeData.RarityColor(rarity), TextAnchor.MiddleLeft);
            view.Name.horizontalOverflow = HorizontalWrapMode.Wrap;
            Fit(view.Name, 9, 13);
            view.Sub = Say(rt, "", 10, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleLeft);
            Wardrobe.At(view.Sub.rectTransform, 34f + view.Gap, 16f, view.NameW, 13f);
            Fit(view.Sub, 8, 10);

            var look = Wardrobe.Arrow(rt, "", () => MarketLook.Show(id, global::NewAgeQoL.Lang.Game(RecipeData.ThingName(id))));
            Wardrobe.At((RectTransform)look.transform, w - 150f, 4f, 22f, 22f);
            look.GetComponent<Image>().color = MarketLook.Any ? WardrobeLook.Field : WardrobeLook.Mix(WardrobeLook.Field, WardrobeLook.Tab, 0.5f);
            var lookEdge = look.gameObject.AddComponent<Outline>();
            lookEdge.effectColor = WardrobeLook.FieldEdge;
            lookEdge.effectDistance = new Vector2(1f, -1f);
            var bagGo = new GameObject("bag", typeof(RectTransform), typeof(Image));
            bagGo.transform.SetParent(look.transform, false);
            OnlineWindow.Place((RectTransform)bagGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 4f), new Vector2(-4f, -4f));
            var bag = bagGo.GetComponent<Image>();
            bag.sprite = global::NewAgeQoL.Icons.Bag();
            bag.preserveAspect = true;
            bag.raycastTarget = false;
            bag.color = MarketLook.Any ? WardrobeLook.Accent : WardrobeLook.Faint;
            look.gameObject.AddComponent<CraftNote>().Text = () => MarketLook.Here
                ? global::NewAgeQoL.Lang.T("Предложения на рынке")
                : MarketLook.ShopHere
                    ? global::NewAgeQoL.Lang.T("Купить в магазине, у которого стоите")
                    : global::NewAgeQoL.Lang.T("Купить: когда стоите на рынке или в магазине, где её продают");

            view.Amount = Say(rt, "", 13, FontStyle.Bold, WardrobeLook.Bright, TextAnchor.MiddleRight);
            Wardrobe.At(view.Amount.rectTransform, w - 124f, 1f, 118f, 16f);
            Fit(view.Amount, 9, 13);
            view.Rest = Say(rt, "", 10, FontStyle.Bold, WardrobeLook.Accent, TextAnchor.MiddleRight);
            Wardrobe.At(view.Rest.rectTransform, w - 124f, 16f, 118f, 13f);
            Fit(view.Rest, 8, 10);
            return view;
        }

        private static void PaintDrop(DropView view, Spec spec)
        {
            if (view.Back == null) return;
            long count = spec.Total;
            long mine = Mine(spec.Id);
            bool enough = mine >= count;
            view.Back.color = enough ? WardrobeLook.Mix(WardrobeLook.Tab, WardrobeLook.Good, 0.32f)
                : spec.Depth > 0 ? WardrobeLook.Mix(WardrobeLook.Tab, WardrobeLook.Field, 0.5f)
                : WardrobeLook.Tab;
            bool warn;
            string note = PartNote(spec.Id, count, spec.Here, spec.Tree, out warn);
            bool noted = note.Length > 0;
            Wardrobe.At(view.Name.rectTransform, 34f + view.Gap, 0f, view.NameW, noted ? 17f : 30f);
            if (view.Sub.gameObject.activeSelf != noted) view.Sub.gameObject.SetActive(noted);
            view.Sub.text = note;
            view.Sub.color = warn ? WardrobeLook.Accent : WardrobeLook.Label;
            view.Amount.text = mine.ToString(CultureInfo.InvariantCulture) + " / " + count.ToString(CultureInfo.InvariantCulture);
            view.Amount.color = enough ? WardrobeLook.Good : WardrobeLook.Bright;
            view.Rest.text = enough ? global::NewAgeQoL.Lang.T("хватает")
                : view.Part ? global::NewAgeQoL.Lang.F("скрафтить {0}", count - mine)
                : global::NewAgeQoL.Lang.F("не хватает {0}", count - mine);
            view.Rest.color = enough ? WardrobeLook.Good : WardrobeLook.Accent;
        }

        private static long Mine(int id) => Bag(id) + Storage.QtyOf(id);

        private static long Bag(int id)
        {
            long had;
            if (Flasks.Scanning && BagSnap.TryGetValue(id, out had)) return had;
            long now = Flasks.QtyOf(id);
            if (!Flasks.Scanning) BagSnap[id] = now;
            return now;
        }

        private static string OwnedKey()
        {
            var at = Storage.Updated;
            var key = new System.Text.StringBuilder(at.HasValue ? at.Value.Ticks.ToString(CultureInfo.InvariantCulture) : "-");
            foreach (int id in DropIds) key.Append(',').Append(Mine(id));
            foreach (int id in RecipeIds) key.Append(',').Append(Mine(id));
            key.Append(Artifacts.NearStorage() ? ",box" : ",far");
            key.Append(",c").Append(Trades.Craft.ToString(CultureInfo.InvariantCulture)).Append(",p").Append(Trades.Changes.ToString(CultureInfo.InvariantCulture));
            key.Append(BagWait() ? ",wait" : ",bag");
            return key.ToString();
        }

        private static string StorageNote()
        {
            var at = Storage.Updated;
            if (!at.HasValue)
                return global::NewAgeQoL.Lang.T("Хранилище ещё не просмотрено, посчитан только инвентарь. Зайдите в хранилище, и мод его запомнит.");
            return global::NewAgeQoL.Lang.F("Хранилище запомнено {0} (Киев). Положенное без мода учтётся при следующем заходе в хранилище.",
                Kyiv.From(at.Value).ToString("dd.MM HH:mm", CultureInfo.InvariantCulture));
        }

        private static void Owned()
        {
            if (Time.unscaledTime < _ownedAt) return;
            _ownedAt = Time.unscaledTime + 1f;
            Repaint();
            if (DropIds.Count == 0 && RecipeIds.Count == 0 || OwnedKey() == _ownedSaid) return;
            Plugin.Trace("[craft] stock in bag or storage changed, recounting");
            Recount();
        }

        private static string SavePath
        {
            get { return Path.Combine(Path.Combine(BepInEx.Paths.ConfigPath, "newage.qol"), "craftcart.txt"); }
        }

        internal static void SaveCart() => Save();

        internal static void RereadCart()
        {
            _loaded = false;
            Wanted.Clear();
            Variants.Clear();
            Load();
            Restore();
        }

        private static void Load()
        {
            if (_loaded) return;
            try
            {
                string path = SavePath;
                Bins.Clear();
                Bins.Add(new Bin());
                _bin = 0;
                int seen = 0;
                _flat = false;
                int active = 0;
                if (File.Exists(path))
                    foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        var parts = raw.Split('\t');
                        int id, value;
                        if (parts.Length < 3
                            || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out id) || id <= 0
                            || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) continue;
                        if (parts[0] == "bin")
                        {
                            if (seen > 0)
                            {
                                if (Bins.Count >= MostBins) break;
                                Bins.Add(new Bin());
                                _bin = Bins.Count - 1;
                            }
                            seen++;
                            if (value == 1) active = _bin;
                        }
                        else if (parts[0] == "cart")
                        {
                            int recipe;
                            if (parts.Length < 4 || !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out recipe)) recipe = 0;
                            if (value >= 1 && !Cart.Exists(line => line.Id == id && line.Recipe == recipe)) Cart.Add(new Line { Id = id, Count = Mathf.Clamp(value, 1, 99999), Recipe = recipe });
                        }
                        else if (parts[0] == "variant") Wanted[id] = value;
                        else if (parts[0] == "flat") _flat = value == 1;
                    }
                _bin = active;
                _loaded = true;
                _saved = Dump();
                Plugin.Trace("[craft] carts read: " + Bins.Count + ", open " + (_bin + 1) + ": " + Cart.Count + " items");
            }
            catch (Exception e) { Plugin.Warn("[craft] reading cart: " + e.Message); }
        }

        private static void Restore()
        {
            foreach (var pair in Wanted)
            {
                var list = RecipeData.Making(pair.Key);
                if (list == null) continue;
                int index = list.FindIndex(one => one.Id == pair.Value);
                if (index < 0) index = list.FindIndex(one => one.Profession == pair.Value);
                if (index >= 0) Variants[pair.Key] = index;
            }
        }

        private static string Dump()
        {
            var text = new StringBuilder();
            if (_flat) text.Append("flat\t1\t1\n");
            foreach (var pair in Wanted)
                text.Append("variant\t").Append(pair.Key.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            for (int i = 0; i < Bins.Count; i++)
            {
                var bin = Bins[i];
                text.Append("bin\t").Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append('\t').Append(i == _bin ? "1" : "0").Append('\n');
                foreach (var line in bin.Lines)
                    text.Append("cart\t").Append(line.Id.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(line.Count.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(line.Recipe.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            return text.ToString();
        }

        private static void Save()
        {
            if (!_loaded) return;
            string text = Dump();
            if (text == _saved) return;
            try
            {
                string path = SavePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (!File.Exists(path)) File.Move(temp, path);
                else
                {
                    try { File.Replace(temp, path, null); }
                    catch (Exception e)
                    {
                        Plugin.Caught("[craft] atomic replace failed, replacing in steps: " + e.Message);
                        File.Delete(path);
                        File.Move(temp, path);
                    }
                }
                _saved = text;
            }
            catch (Exception e) { Plugin.Warn("[craft] saving cart: " + e.Message); }
        }
    }
}
