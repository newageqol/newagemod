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
        private static void Build()
        {
            Close();
            var go = new GameObject("QoLCraftCalc", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            _veil = go.GetComponent<CanvasGroup>();
            _veil.alpha = 0f;
            _veilUntil = Time.frameCount + 2;
            _canvasGo = go;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 831;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            UiScale.Own(scaler);
            go.AddComponent<CraftCalcTicker>();

            var backGo = new GameObject("backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backGo.transform.SetParent(go.transform, false);
            var brt = (RectTransform)backGo.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            backGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            backGo.GetComponent<Button>().onClick.AddListener(Close);

            var panelGo = new GameObject("panel", typeof(RectTransform), typeof(Image), typeof(Outline));
            panelGo.transform.SetParent(go.transform, false);
            var prt = (RectTransform)panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, PanelH);
            prt.anchoredPosition = Vector2.zero;
            _panel = prt;
            Shrink();
            var back = panelGo.GetComponent<Image>();
            back.color = WardrobeLook.Window;
            back.sprite = OnlineWindow.Rounded(16);
            back.type = Image.Type.Sliced;
            WardrobeLook.Frame(panelGo, WardrobeLook.Edge);
            var panel = panelGo.transform;

            var title = Say(panel, global::NewAgeQoL.Lang.T("Калькулятор крафта"), 22, FontStyle.Bold, WardrobeLook.Bright, TextAnchor.MiddleLeft);
            Wardrobe.At(title.rectTransform, 20f, 12f, 400f, 36f);
            OnlineWindow.MakeCloseButton(panel, Close);

            BuildList(Wardrobe.Box(panel, "things", 16f, Top, ListW, BodyH, WardrobeLook.Card, 12));
            BuildMiddle(Wardrobe.Box(panel, "recipe", MidX, Top, MidW, BodyH, WardrobeLook.Card, 12));
            BuildCart(Wardrobe.Box(panel, "cart", CartX, Top, CartW, BodyH, WardrobeLook.Card, 12));
        }

        private static void BuildList(RectTransform box)
        {
            _search = OnlineWindow.MakeInput(box, ListW - 24f, global::NewAgeQoL.Lang.T("Поиск: вещь"));
            Wardrobe.At((RectTransform)_search.transform, 12f, 12f, ListW - 24f, 36f);
            WardrobeLook.Style(_search);
            _search.characterLimit = 40;
            _search.onValueChanged.AddListener(text =>
            {
                _typed = text;
                _filterAt = Time.unscaledTime + 0.25f;
            });

            Wardrobe.At((RectTransform)Wardrobe.Arrow(box, "‹", () => Step(-1)).transform, 12f, 56f, 34f, 32f);
            var field = Wardrobe.Box(box, "craft", 50f, 56f, ListW - 24f - 76f, 32f, WardrobeLook.Field, 8);
            _craftText = Say(field, "", 14, FontStyle.Bold, WardrobeLook.Bright, TextAnchor.MiddleCenter);
            OnlineWindow.Place(_craftText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(6f, 0f), new Vector2(-6f, 0f));
            _craftText.resizeTextForBestFit = true;
            _craftText.resizeTextMinSize = 10;
            _craftText.resizeTextMaxSize = 14;
            Wardrobe.At((RectTransform)Wardrobe.Arrow(box, "›", () => Step(1)).transform, ListW - 12f - 34f, 56f, 34f, 32f);

            var levelLabel = Say(box, global::NewAgeQoL.Lang.T("Вещь, ур. от"), 14, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleLeft);
            Wardrobe.At(levelLabel.rectTransform, 14f, 94f, 90f, 32f);
            _fromField = LevelInput(box, _from);
            Wardrobe.At((RectTransform)_fromField.transform, 106f, 94f, 70f, 32f);
            var toLabel = Say(box, global::NewAgeQoL.Lang.T("до"), 14, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleCenter);
            Wardrobe.At(toLabel.rectTransform, 180f, 94f, 34f, 32f);
            _toField = LevelInput(box, _to);
            Wardrobe.At((RectTransform)_toField.transform, 218f, 94f, 70f, 32f);

            var skillLabel = Say(box, global::NewAgeQoL.Lang.T("Профессия от"), 14, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleLeft);
            Wardrobe.At(skillLabel.rectTransform, 14f, 132f, 90f, 32f);
            Fit(skillLabel, 10, 14);
            _skillFromField = LevelInput(box, _skillFrom);
            Wardrobe.At((RectTransform)_skillFromField.transform, 106f, 132f, 70f, 32f);
            var skillToLabel = Say(box, global::NewAgeQoL.Lang.T("до"), 14, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleCenter);
            Wardrobe.At(skillToLabel.rectTransform, 180f, 132f, 34f, 32f);
            _skillToField = LevelInput(box, _skillTo);
            Wardrobe.At((RectTransform)_skillToField.transform, 218f, 132f, 70f, 32f);

            _found = Say(box, "", 12, FontStyle.Normal, WardrobeLook.Faint, TextAnchor.MiddleLeft);
            Wardrobe.At(_found.rectTransform, 14f, 168f, ListW - 28f, 20f);
            Fit(_found, 9, 12);

            _itemsScroll = Scroller(box, 8f, 192f, ListW - 16f, BodyH - 200f, 2f, out _items);

            var up = Wardrobe.GameButton(box, "↑", ToTop, false);
            Wardrobe.At(up, ListW - 20f - 44f, BodyH - 20f - 44f, 44f, 44f);
            var look = up.GetComponent<Image>();
            look.sprite = OnlineWindow.Disc();
            look.type = Image.Type.Simple;
            look.color = WardrobeLook.Accent;
            foreach (var label in up.GetComponentsInChildren<Text>(true))
            {
                label.color = WardrobeLook.OnAccent;
                label.resizeTextMaxSize = 22;
                label.fontSize = 22;
            }
            var edge = up.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0f, 0f, 0f, 0.5f);
            edge.effectDistance = new Vector2(1f, -1f);
            _toTop = up.gameObject;
            _toTop.SetActive(false);
        }

        private static InputField LevelInput(RectTransform host, int value)
        {
            var field = OnlineWindow.MakeInput(host, 70f, "");
            WardrobeLook.Style(field);
            field.contentType = InputField.ContentType.Custom;
            field.characterValidation = InputField.CharacterValidation.None;
            field.onValidateInput = (text, index, c) => c >= '0' && c <= '9' ? c : '\0';
            field.characterLimit = 3;
            field.textComponent.alignment = TextAnchor.MiddleCenter;
            field.textComponent.fontSize = 15;
            field.SetTextWithoutNotify(value > 0 ? value.ToString() : "");
            field.onValueChanged.AddListener(text => _filterAt = Time.unscaledTime + 0.25f);
            return field;
        }

        private static int Typed(InputField field)
        {
            int value;
            if (field == null || !int.TryParse(field.text, NumberStyles.None, CultureInfo.InvariantCulture, out value)) return 0;
            return value;
        }

        private static void ToTop()
        {
            if (_itemsScroll == null || _items == null) return;
            _itemsScroll.StopMovement();
            _items.anchoredPosition = new Vector2(_items.anchoredPosition.x, 0f);
        }

        private static void BuildMiddle(RectTransform box)
        {
            var headGo = new GameObject("head", typeof(RectTransform));
            headGo.transform.SetParent(box, false);
            _head = (RectTransform)headGo.transform;
            Wardrobe.At(_head, 0f, 0f, MidW, 214f);

            var need = Say(box, global::NewAgeQoL.Lang.T("Из чего крафтится"), 16, FontStyle.Bold, WardrobeLook.Accent, TextAnchor.MiddleLeft);
            Wardrobe.At(need.rectTransform, 16f, 214f, MidW - 32f, 28f);
            _treeScroll = Scroller(box, 8f, 246f, MidW - 16f, BodyH - 254f, 2f, out _tree);
        }

        private static void BuildCart(RectTransform box)
        {
            _cartTitle = Say(box, global::NewAgeQoL.Lang.T("Корзина"), 16, FontStyle.Bold, WardrobeLook.Accent, TextAnchor.MiddleLeft);
            Wardrobe.At(_cartTitle.rectTransform, 16f, 10f, CartW - 290f, 30f);
            Fit(_cartTitle, 11, 16);
            _make = Wardrobe.GameButton(box, global::NewAgeQoL.Lang.T("Скрафтить"), Make, false);
            Wardrobe.At(_make, CartW - 260f, 10f, 126f, 30f);
            _make.gameObject.AddComponent<CraftNote>().Text = MakeNote;
            var makeEdge = _make.gameObject.AddComponent<Outline>();
            makeEdge.effectDistance = new Vector2(1.5f, -1.5f);
            var makeButton = _make.GetComponent<Button>();
            var makeColors = makeButton.colors;
            makeColors.disabledColor = Color.white;
            makeButton.colors = makeColors;
            _clear = Wardrobe.GameButton(box, global::NewAgeQoL.Lang.T("Очистить"), ClearCart, true);
            Wardrobe.At(_clear, CartW - 128f, 10f, 112f, 30f);
            var binsGo = new GameObject("bins", typeof(RectTransform));
            binsGo.transform.SetParent(box, false);
            _bins = (RectTransform)binsGo.transform;
            Wardrobe.At(_bins, 8f, 46f, CartW - 16f, BinH);
            _cartView = (RectTransform)Scroller(box, 8f, CartY, CartW - 16f, CartMax, 2f, out _cart).transform;

            var drop = Say(box, global::NewAgeQoL.Lang.T("Всего дропа"), 16, FontStyle.Bold, WardrobeLook.Accent, TextAnchor.MiddleLeft);
            Fit(drop, 11, 16);
            _dropTitle = drop;
            _dropHead = drop.rectTransform;
            _flatBox = FlatBox(box);
            _dropView = (RectTransform)Scroller(box, 8f, 0f, CartW - 16f, 100f, 2f, out _drops).transform;
            FitCart();
        }

        private static void FitCart()
        {
            if (_cartView == null || _dropHead == null || _dropView == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(_cart);
            float h = Mathf.Clamp(LayoutUtility.GetPreferredHeight(_cart), 50f, CartMax);
            Wardrobe.At(_cartView, 8f, CartY, CartW - 16f, h);
            float y = CartY + h + 8f;
            Wardrobe.At(_dropHead, 16f, y, CartW - 30f - FlatW, 28f);
            if (_flatBox != null) Wardrobe.At(_flatBox, CartW - 14f - FlatW, y + 2f, FlatW, 24f);
            Wardrobe.At(_dropView, 8f, y + 32f, CartW - 16f, BodyH - y - 32f - 8f);
        }

        private static ScrollRect Scroller(RectTransform host, float x, float y, float w, float h, float gap, out RectTransform content)
        {
            var scrollGo = new GameObject("scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(host, false);
            var catcher = scrollGo.GetComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);
            catcher.raycastTarget = true;
            var srt = (RectTransform)scrollGo.transform;
            Wardrobe.At(srt, x, y, w, h);
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 40f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var contentGo = new GameObject("content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            content = (RectTransform)contentGo.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = gap;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = srt;
            return scroll;
        }

        private static void Step(int by)
        {
            var crafts = RecipeData.Professions;
            int index = crafts.IndexOf(_craft) + 1;
            int count = crafts.Count + 1;
            index = ((index + by) % count + count) % count;
            _craft = index == 0 ? 0 : crafts[index - 1];
            Refilter();
        }

        private static void Refilter()
        {
            Fill();
            if (_picked == 0) return;
            if (Listed.Contains(_picked))
            {
                Pick(_picked);
                Reveal(Listed.IndexOf(_picked));
            }
        }

        private static void Reveal(int index)
        {
            if (index < 0 || _items == null || _itemsScroll == null) return;
            if (_drawn <= index) Draw(index + 1 - _drawn + Batch);
            Mark();
            Icons();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_items);
            var view = _itemsScroll.viewport;
            if (view == null) return;
            float row = RowH + 2f;
            float room = view.rect.height;
            float most = Mathf.Max(0f, _items.rect.height - room);
            float y = Mathf.Clamp(index * row - (room - RowH) * 0.5f, 0f, most);
            _itemsScroll.StopMovement();
            _items.anchoredPosition = new Vector2(_items.anchoredPosition.x, y);
        }

        private static bool Fits(int thing)
        {
            var list = RecipeData.Making(thing);
            if (list == null) return false;
            if (_from > 0 || _to > 0)
            {
                int level = LevelOf(thing);
                if (_from > 0 && level < _from) return false;
                if (_to > 0 && level > _to) return false;
            }
            foreach (var recipe in list)
            {
                if (_craft != 0 && recipe.Profession != _craft) continue;
                if (_skillFrom > 0 && recipe.Skill < _skillFrom) continue;
                if (_skillTo > 0 && recipe.Skill > _skillTo) continue;
                if (_query.Length == 0 || recipe.Find.Contains(_query)) return true;
            }
            return false;
        }

        private static void Fill()
        {
            if (_items == null) return;
            if (_craftText != null) _craftText.text = _craft == 0 ? global::NewAgeQoL.Lang.T("Все профессии") : RecipeData.Profession(_craft);
            Clear(_items);
            ItemBacks.Clear();
            Prune();
            Listed.Clear();
            foreach (int thing in Things)
                if (Fits(thing)) Listed.Add(thing);
            _drawn = 0;
            int total = Listed.Count;
            if (total == 0) Note(_items, global::NewAgeQoL.Lang.T("Ничего не нашлось"));
            if (_found != null)
            {
                string many = Wardrobe.Plural(total, global::NewAgeQoL.Lang.T("вещь"), global::NewAgeQoL.Lang.T("вещи"), global::NewAgeQoL.Lang.T("вещей"));
                if (_query.Length > 0) _found.text = global::NewAgeQoL.Lang.F("Найдено: {0} {1}", total, many);
                else if (_from > 0 || _to > 0 || _skillFrom > 0 || _skillTo > 0) _found.text = global::NewAgeQoL.Lang.F("Подходит {0} {1}", total, many);
                else if (_craft != 0) _found.text = global::NewAgeQoL.Lang.F("В этой профессии {0} {1}", total, many);
                else _found.text = global::NewAgeQoL.Lang.F("Всего {0} {1}, многие крафтятся в нескольких профессиях", total, many);
            }
            if (_itemsScroll != null) _itemsScroll.verticalNormalizedPosition = 1f;
            Draw(Batch);
            Mark();
            Icons();
        }

        private static void Draw(int count)
        {
            int until = Math.Min(Listed.Count, _drawn + count);
            for (; _drawn < until; _drawn++) ItemRow(Listed[_drawn]);
        }

        private static void More()
        {
            if (_items == null || _itemsScroll == null || _drawn >= Listed.Count) return;
            var view = _itemsScroll.viewport;
            if (view == null) return;
            float left = _items.rect.height - view.rect.height - _items.anchoredPosition.y;
            if (left > Ahead) return;
            Draw(Batch);
            Mark();
            Icons();
        }

        private static void ItemRow(int thing)
        {
            var recipe = InCraft(thing);
            var info = RecipeData.Thing(thing);
            int rarity = info != null ? info.Rarity : recipe.ResultRarity;
            var rt = Clickable(_items, "thing" + thing, RowH, () => Pick(thing));
            ItemBacks[thing] = rt.GetComponent<Image>();
            Icon(rt, info != null && !string.IsNullOrEmpty(info.Image) ? info.Image : recipe.ResultImage, 6f, 5f, 40f, rarity, thing);
            var name = Say(rt, global::NewAgeQoL.Lang.Game(RecipeData.ThingName(thing)), 14, FontStyle.Bold, WardrobeData.RarityColor(rarity), TextAnchor.MiddleLeft);
            Wardrobe.At(name.rectTransform, 54f, 4f, ListW - 16f - 62f, 22f);
            Fit(name, 10, 14);
            var all = RecipeData.Making(thing);
            string sub;
            if (_craft == 0 && all.Count > 1)
            {
                int low = int.MaxValue;
                foreach (var one in all) low = Math.Min(low, one.Skill);
                sub = global::NewAgeQoL.Lang.F("{0} {1}, нужно от {2}", all.Count, Wardrobe.Plural(all.Count, global::NewAgeQoL.Lang.T("профессия"), global::NewAgeQoL.Lang.T("профессии"), global::NewAgeQoL.Lang.T("профессий")), low);
            }
            else sub = global::NewAgeQoL.Lang.F("нужно: {0} {1}", RecipeData.Profession(recipe.Profession), recipe.Skill);
            int level = LevelOf(thing);
            if (level > 0) sub = global::NewAgeQoL.Lang.F("вещь ур. {0} · {1}", level, sub);
            var line = Say(rt, sub, 12, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleLeft);
            Wardrobe.At(line.rectTransform, 54f, 26f, ListW - 16f - 62f, 20f);
            Fit(line, 9, 12);
        }

        private static void Mark()
        {
            foreach (var pair in ItemBacks)
                if (pair.Value != null) pair.Value.color = pair.Key == _picked ? WardrobeLook.Mix(WardrobeLook.Card, WardrobeLook.Accent, 0.22f) : WardrobeLook.Tab;
        }

        private static void Pick(int thing, bool filter = true)
        {
            if (RecipeData.Making(thing) == null) return;
            if (thing != _picked)
            {
                _picked = thing;
                _qty = 1;
                Open.Clear();
            }
            var list = RecipeData.Making(thing);
            var now = Variant(thing);
            if (filter && _craft != 0 && now != null && list.Count > 1)
            {
                int index = now.Profession == _craft ? list.IndexOf(now) : list.FindIndex(one => one.Profession == _craft);
                int had;
                if (index >= 0 && (!Variants.TryGetValue(thing, out had) || had != index))
                {
                    Choose(thing, list, index);
                    Recount();
                }
            }
            Mark();
            Head();
            Tree();
            if (_treeScroll != null) _treeScroll.verticalNormalizedPosition = 1f;
        }
    }
}
