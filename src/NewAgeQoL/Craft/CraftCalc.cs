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
        private const float PanelW = 1500f;
        private const float PanelH = 1000f;
        private const float Top = 60f;
        private const float BodyH = PanelH - Top - 16f;
        private const float ListW = 360f;
        private const float MidX = 16f + ListW + 12f;
        private const float MidW = 470f;
        private const float CartX = MidX + MidW + 12f;
        private const float CartW = PanelW - CartX - 16f;
        private const float RowH = 50f;
        private const float Indent = 22f;
        private const int Batch = 40;
        private const float Ahead = 400f;
        private const int Deepest = 12;

        private sealed class Pic
        {
            internal Image Image;
            internal string Name;
        }

        private sealed class Line
        {
            internal int Id;
            internal int Count;
            internal int Recipe;
        }

        private const int MostBins = 10;

        private sealed class Bin
        {
            internal readonly List<Line> Lines = new List<Line>();
        }

        private static GameObject _canvasGo;
        private static RectTransform _items;
        private static ScrollRect _itemsScroll;
        private static GameObject _toTop;
        private static RectTransform _head;
        private static RectTransform _tree;
        private static ScrollRect _treeScroll;
        private static RectTransform _cart;
        private static RectTransform _drops;
        private static RectTransform _cartView;
        private static RectTransform _dropHead;
        private static RectTransform _dropView;
        private static Text _found;
        private static Text _craftText;
        private static InputField _fromField;
        private static InputField _toField;
        private static InputField _skillFromField;
        private static InputField _skillToField;
        private static InputField _search;
        private static InputField _qtyField;
        private static readonly List<Pic> Pics = new List<Pic>();
        private static readonly Dictionary<int, Image> ItemBacks = new Dictionary<int, Image>();
        private static readonly List<int> Things = new List<int>();
        private static readonly List<int> Listed = new List<int>();
        private static int _drawn;

        private static readonly List<Bin> Bins = new List<Bin> { new Bin() };
        private static int _bin;
        private static List<Line> Cart => Bins[_bin].Lines;
        private static RectTransform _bins;
        private static Text _cartTitle;
        private static RectTransform _clear;
        private static RectTransform _make;
        private static RectTransform _panel;
        private static readonly Dictionary<int, int> Variants = new Dictionary<int, int>();
        private static readonly HashSet<string> Open = new HashSet<string>();
        private static readonly Dictionary<int, int> Wanted = new Dictionary<int, int>();
        private static readonly Dictionary<int, int> Painted = new Dictionary<int, int>();
        private static bool _loaded;
        private static string _saved;
        private static Text _dropTitle;
        private static bool _flat;
        private static RectTransform _flatBox;
        private static Image _flatPlate;
        private static Text _flatTick;

        private static int _craft;
        private static int _from;
        private static int _to;
        private static int _skillFrom;
        private static int _skillTo;
        private static int _picked;
        private static int _qty = 1;
        private static string _query = "";
        private static string _typed = "";
        private static float _filterAt;
        private static int _hoverId;
        private static float _hoverAt;
        private static int _tipFor;
        private static GameObject _tip;
        private static Text _tipText;
        private static Text _note;
        private static int _seenData;
        private static float _iconsAt;
        private static readonly List<DropView> Shown = new List<DropView>();
        private static readonly Dictionary<int, long> BagSnap = new Dictionary<int, long>();
        private static CanvasGroup _veil;
        private static float _openedAt;
        private static int _veilUntil;

        internal static void Show()
        {
            try
            {
                if (!RecipeData.Ready)
                {
                    Notice.Show(global::NewAgeQoL.Lang.T("Калькулятор крафта: в сборке нет рецептов"), 6f);
                    return;
                }
                RecipeData.Fetch();
                Load();
                if (_seenData != RecipeData.Version)
                {
                    Things.Clear();
                    Variants.Clear();
                    Drop();
                }
                _seenData = RecipeData.Version;
                Restore();
                Collect();
                _query = "";
                _typed = "";
                if (_picked == 0 || RecipeData.Making(_picked) == null) _picked = Things.Count > 0 ? Things[0] : 0;
                Build();
                Fill();
                Pick(_picked);
                Recount();
                Flasks.RequestScan();
                Artifacts.RequestStorage();
                Trades.AskCraft(true);
                _openedAt = Time.unscaledTime;
                Journal.Trace("[craft] window opened: items " + Things.Count + ", in cart " + Cart.Count + ", at storage " + Artifacts.NearStorage());
            }
            catch (Exception e) { Journal.Fault("[craft] window: " + e); Close(); }
        }

        internal static bool Has(int thing) => thing > 0 && RecipeData.Ready && RecipeData.Making(thing) != null;

        internal static int Crafted(int thing, string name)
        {
            if (Has(thing)) return thing;
            if (string.IsNullOrEmpty(name) || !RecipeData.Ready) return 0;
            foreach (var recipe in RecipeData.Recipes)
            {
                string made = RecipeData.ThingName(recipe.Result);
                if (string.Equals(made, name, StringComparison.CurrentCultureIgnoreCase)
                    || string.Equals(global::NewAgeQoL.Lang.Game(made), name, StringComparison.CurrentCultureIgnoreCase)) return recipe.Result;
            }
            return 0;
        }

        internal static void ShowRecipe(int thing)
        {
            if (!Has(thing)) return;
            _craft = 0;
            _from = 0;
            _to = 0;
            _skillFrom = 0;
            _skillTo = 0;
            _picked = thing;
            Show();
            if (_canvasGo == null) return;
            Pick(thing);
            string name = RecipeData.ThingName(thing);
            if (_search != null && !string.IsNullOrEmpty(name)) _search.text = global::NewAgeQoL.Lang.Game(name);
            Journal.Trace("[craft] opened on recipe of " + name + " (" + thing + ")");
        }

        internal static bool IsOpen => _canvasGo != null;

        private static int _results;

        internal static void Result(CraftResultDialog dialog)
        {
            if (_canvasGo == null || dialog == null) return;
            _results++;
            Under(true);
            dialog.OnDialogDestroy += () =>
            {
                _results = Math.Max(0, _results - 1);
                if (_results == 0) Under(false);
            };
        }

        internal static void Under(bool low)
        {
            if (_canvasGo == null) return;
            var canvas = _canvasGo.GetComponent<Canvas>();
            if (canvas != null) canvas.sortingOrder = low ? 440 : 831;
            _hoverId = 0;
            _hoverNote = null;
            if (_tip != null) _tip.SetActive(false);
        }

        internal static void Close()
        {
            MarketLook.Drop();
            _hoverId = 0;
            _hoverNote = null;
            _tipFor = 0;
            _tip = null;
            _tipText = null;
            if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            _canvasGo = null;
            _items = null;
            _itemsScroll = null;
            _toTop = null;
            _head = null;
            _tree = null;
            _treeScroll = null;
            _cart = null;
            _bins = null;
            _cartTitle = null;
            _clear = null;
            _make = null;
            _panel = null;
            _drops = null;
            _cartView = null;
            _dropHead = null;
            _dropTitle = null;
            _flatBox = null;
            _flatPlate = null;
            _flatTick = null;
            _dropView = null;
            _found = null;
            _craftText = null;
            _fromField = null;
            _toField = null;
            _skillFromField = null;
            _skillToField = null;
            _search = null;
            _qtyField = null;
            Pics.Clear();
            ItemBacks.Clear();
        }

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            if (MarketLook.Open || ShopLook.Open) return false;
            Close();
            return true;
        }

        private static void Shrink()
        {
            if (_panel == null || _canvasGo == null) return;
            var room = ((RectTransform)_canvasGo.transform).rect;
            if (room.width <= 0f || room.height <= 0f) return;
            float k = Mathf.Min(1f, Mathf.Min((room.width - 24f) / PanelW, (room.height - 24f) / PanelH));
            if (Mathf.Abs(_panel.localScale.x - k) > 0.005f) _panel.localScale = new Vector3(k, k, 1f);
        }

        internal static void Tick()
        {
            if (_canvasGo == null) return;
            Shrink();
            if (_veil != null && _veil.alpha < 1f && Time.frameCount >= _veilUntil) _veil.alpha = 1f;
            if (_seenData != RecipeData.Version) Reload();
            if (_filterAt > 0f && Time.unscaledTime >= _filterAt)
            {
                _filterAt = 0f;
                string query = (_typed ?? "").Trim().ToLowerInvariant();
                int from = Typed(_fromField);
                int to = Typed(_toField);
                int skillFrom = Typed(_skillFromField);
                int skillTo = Typed(_skillToField);
                if (query != _query || from != _from || to != _to || skillFrom != _skillFrom || skillTo != _skillTo)
                {
                    _query = query;
                    _from = from;
                    _to = to;
                    _skillFrom = skillFrom;
                    _skillTo = skillTo;
                    Refilter();
                }
            }
            More();
            Tip();
            Owned();
            if (_toTop != null && _items != null)
            {
                bool far = _items.anchoredPosition.y > RowH * 3f;
                if (_toTop.activeSelf != far) _toTop.SetActive(far);
            }
            if (Time.unscaledTime < _iconsAt) return;
            _iconsAt = Time.unscaledTime + 0.4f;
            Icons();
        }

        private static void Reload()
        {
            _seenData = RecipeData.Version;
            Things.Clear();
            Collect();
            if (Things.Count == 0) { Close(); return; }
            if (RecipeData.Making(_picked) == null) _picked = Things[0];
            Drop();
            Variants.Clear();
            Restore();
            Open.Clear();
            Fill();
            Pick(_picked);
            Recount();
            Journal.Trace("[craft] recipes updated, window redrawn");
        }

        private static void Collect()
        {
            if (Things.Count > 0) return;
            var seen = new HashSet<int>();
            foreach (var recipe in RecipeData.Recipes)
                if (seen.Add(recipe.Result)) Things.Add(recipe.Result);
            Things.Sort((a, b) =>
            {
                int c = LevelOf(a).CompareTo(LevelOf(b));
                if (c != 0) return c;
                c = string.Compare(RecipeData.ThingName(a), RecipeData.ThingName(b), StringComparison.CurrentCultureIgnoreCase);
                return c != 0 ? c : a.CompareTo(b);
            });
        }

        private static int LevelOf(int thing)
        {
            var info = RecipeData.Thing(thing);
            if (info != null && info.Level > 0) return info.Level;
            var list = RecipeData.Making(thing);
            return list != null && list.Count > 0 ? list[0].ResultLevel : 0;
        }

        private static Recipe InCraft(int thing)
        {
            var list = RecipeData.Making(thing);
            if (list == null) return null;
            if (_craft != 0)
                foreach (var recipe in list)
                    if (recipe.Profession == _craft) return recipe;
            return Variant(thing);
        }

        private static Recipe Variant(int thing)
        {
            var list = RecipeData.Making(thing);
            if (list == null || list.Count == 0) return null;
            int index;
            if (Variants.TryGetValue(thing, out index) && index >= 0 && index < list.Count) return list[index];
            return list.Count == 1 ? list[0] : Own(list);
        }

        private static Recipe Own(List<Recipe> list)
        {
            foreach (var one in list)
                if (Bag(one.Id) > 0) return one;
            foreach (var one in list)
                if (Storage.QtyOf(one.Id) > 0) return one;
            int craft = Trades.Craft;
            if (craft != 0)
                foreach (var one in list)
                    if (one.Profession == craft) return one;
            return list[0];
        }

        private static Recipe RecipeOf(Line line)
        {
            var list = line.Recipe != 0 ? RecipeData.Making(line.Id) : null;
            var kept = list != null ? list.Find(one => one.Id == line.Recipe) : null;
            return kept ?? Variant(line.Id);
        }

        private static bool Several(int thing)
        {
            var list = RecipeData.Making(thing);
            return list != null && list.Count > 1;
        }

        private static Dictionary<int, Recipe> CartKeys(Dictionary<int, long> runs)
        {
            var keys = new Dictionary<int, Recipe>();
            foreach (var line in Cart)
            {
                var recipe = RecipeOf(line);
                Recipe had;
                int key = recipe == null || !keys.TryGetValue(line.Id, out had) || had.Id == recipe.Id ? line.Id : -recipe.Id;
                if (recipe != null) keys[key] = recipe;
                if (runs != null) Add(runs, key, line.Count);
            }
            return keys;
        }

        private static void Choose(int thing, List<Recipe> list, int index)
        {
            var was = Variant(thing);
            foreach (var bin in Bins)
                foreach (var line in bin.Lines)
                    if (line.Id == thing && line.Recipe == 0 && was != null) line.Recipe = was.Id;
            Variants[thing] = index;
            Wanted[thing] = list[index].Id;
        }

        private static Recipe Drawn(int thing)
        {
            var recipe = Variant(thing);
            if (recipe != null) Painted[thing] = recipe.Id;
            return recipe;
        }

        private static void Repaint()
        {
            foreach (var pair in Painted)
            {
                var recipe = Variant(pair.Key);
                if (recipe == null || recipe.Id == pair.Value) continue;
                Journal.Trace("[craft] own recipe changed for " + pair.Key + ": " + pair.Value + " -> " + recipe.Id);
                Head();
                Tree();
                return;
            }
        }

        private static bool Crafted(int thing) => RecipeData.Making(thing) != null && !RecipeData.Drops(thing);

        private static long Runs(long need, Recipe recipe)
        {
            long per = Math.Max(1, recipe.ResultCount);
            return (need + per - 1) / per;
        }

        private static float Price(Recipe recipe)
        {
            float price;
            return float.TryParse(recipe.Price, NumberStyles.Float, CultureInfo.InvariantCulture, out price) ? price : 0f;
        }

        private const float CartMax = 320f;
        private const float BinH = 36f;
        private const float CartY = 46f + BinH + 6f;

        private static bool _recounting;
        private static bool _again;

        private static readonly List<int> RecipeIds = new List<int>();
        private static bool _making;
        private static string _makeState = "";

        private static readonly List<int> DropIds = new List<int>();
        private static string _ownedSaid;
        private static float _ownedAt;

        private static Func<string> _hoverNote;
    }

    [HarmonyLib.HarmonyPatch(typeof(CraftResultDialog), "InitializeDialog")]
    internal static class CraftResultUnderPatch
    {
        private static void Postfix(CraftResultDialog __instance)
        {
            try { CraftCalc.Result(__instance); }
            catch (Exception slip) { Journal.Slip("[CraftCalc.Result]", slip); }
        }
    }
}
