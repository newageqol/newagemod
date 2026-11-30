using System;
using System.Collections.Generic;
using System.Text;
using Transport.Messages.Common.List;
using Transport.Messages.Responses.Combat;
using Transport.Messages.Responses.Combat.States;
using Transport.Messages.Responses.User.Info;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class FighterHint
    {
        private static void Build()
        {
            if (_board != null) return;
            var canvasGo = new GameObject("QoLFighterHint", typeof(Canvas), typeof(CanvasScaler));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 690;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            CanvasScaler sample = null;
            foreach (var one in UnityEngine.Object.FindObjectsOfType<CanvasScaler>())
            {
                if (one == null || one == scaler) continue;
                var owner = one.GetComponent<Canvas>();
                if (owner == null || owner.renderMode == RenderMode.WorldSpace) continue;
                if (sample == null || one.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) sample = one;
                if (one.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) break;
            }
            if (sample != null)
            {
                scaler.uiScaleMode = sample.uiScaleMode;
                scaler.referenceResolution = sample.referenceResolution;
                scaler.screenMatchMode = sample.screenMatchMode;
                scaler.matchWidthOrHeight = sample.matchWidthOrHeight;
                scaler.scaleFactor = sample.scaleFactor;
                UiScale.Own(scaler);
            }
            _host = (RectTransform)canvasGo.transform;

            var boardGo = new GameObject("board", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter), typeof(CanvasGroup));
            boardGo.transform.SetParent(canvasGo.transform, false);
            _board = (RectTransform)boardGo.transform;
            _board.anchorMin = _board.anchorMax = new Vector2(0f, 0f);
            _board.pivot = new Vector2(0f, 1f);
            _veil = boardGo.GetComponent<CanvasGroup>();
            _veil.blocksRaycasts = false;
            _veil.interactable = false;
            var back = boardGo.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Popup;
            back.raycastTarget = false;
            var ol = boardGo.GetComponent<Outline>();
            ol.effectColor = WardrobeLook.Edge;
            ol.effectDistance = new Vector2(1f, -1f);
            var vlg = boardGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(7, 7, 4, 5);
            vlg.spacing = 1f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = boardGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _ble = boardGo.AddComponent<LayoutElement>();
            _ble.preferredWidth = BoardW; _ble.minWidth = BoardW;
            _board.sizeDelta = new Vector2(BoardW, 100f);

            _title = Line(_board, 12, FontStyle.Bold, WardrobeLook.Bright, TextAnchor.MiddleCenter);
            _range = Line(_board, 12, FontStyle.Bold, new Color32(130, 225, 255, 255), TextAnchor.MiddleCenter);
            _meta = Line(_board, 9, FontStyle.Normal, WardrobeLook.Body, TextAnchor.MiddleCenter);
            _branch = Line(_board, 9, FontStyle.Normal, WardrobeLook.Label, TextAnchor.MiddleCenter);
            _branch.text = "";
            _branch.gameObject.SetActive(false);
            Bars(_board);
            DrinkRow(_board);
            Rule(_board);
            var rowsGo = new GameObject("rows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            rowsGo.transform.SetParent(_board, false);
            var rl = rowsGo.GetComponent<VerticalLayoutGroup>();
            rl.spacing = 1f;
            rl.childControlWidth = true;
            rl.childControlHeight = true;
            rl.childForceExpandWidth = true;
            rl.childForceExpandHeight = false;
            var rf = rowsGo.GetComponent<ContentSizeFitter>();
            rf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            rf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _rows = rowsGo.transform;

            _measure = Line(_board, CellFont, FontStyle.Normal, new Color32(255, 255, 255, 0), TextAnchor.MiddleLeft);
            _measure.horizontalOverflow = HorizontalWrapMode.Overflow;
            _measure.enabled = false;
            var mle = _measure.gameObject.AddComponent<LayoutElement>();
            mle.ignoreLayout = true;

            _tableW = 0f;
            _rowsSig = "";
            _board.gameObject.SetActive(false);
        }

        private static void Bars(Transform host)
        {
            _barsGo = new GameObject("bars", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            _barsGo.transform.SetParent(host, false);
            var row = _barsGo.GetComponent<HorizontalLayoutGroup>();
            row.spacing = 8f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var le = _barsGo.GetComponent<LayoutElement>();
            le.preferredHeight = 14f; le.minHeight = 14f;

            _hp = Pair(_barsGo.transform, Heart(), new Color32(255, 106, 90, 255));
            _mp = Pair(_barsGo.transform, Icon(EActionParamIconType.MANA_COST), new Color32(109, 179, 255, 255));
            _sp = Pair(_barsGo.transform, Icon(EActionParamIconType.STAMINA_COST), new Color32(255, 210, 87, 255));
        }

        private static void DrinkRow(Transform host)
        {
            _drinksGo = new GameObject("drinks", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            _drinksGo.transform.SetParent(host, false);
            var row = _drinksGo.GetComponent<HorizontalLayoutGroup>();
            row.spacing = 6f;
            row.padding = new RectOffset(0, 0, 2, 2);
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var le = _drinksGo.GetComponent<LayoutElement>();
            le.preferredHeight = 24f; le.minHeight = 24f;

            for (int k = 0; k < Drinks.Kinds; k++)
            {
                var chip = new GameObject("drink", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                chip.transform.SetParent(_drinksGo.transform, false);
                var back = chip.GetComponent<Image>();
                back.sprite = OnlineWindow.Rounded(8);
                back.type = Image.Type.Sliced;
                back.color = new Color(1f, 1f, 1f, 0.07f);
                back.raycastTarget = false;
                var lay = chip.GetComponent<HorizontalLayoutGroup>();
                lay.padding = new RectOffset(4, 7, 1, 1);
                lay.spacing = 3f;
                lay.childAlignment = TextAnchor.MiddleCenter;
                lay.childControlWidth = true;
                lay.childControlHeight = true;
                lay.childForceExpandWidth = false;
                lay.childForceExpandHeight = false;
                var cle = chip.GetComponent<LayoutElement>();
                cle.preferredHeight = 20f; cle.minHeight = 20f;

                var iconGo = new GameObject("flask", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                iconGo.transform.SetParent(chip.transform, false);
                var icon = iconGo.GetComponent<Image>();
                icon.sprite = Drinks.Flask(k);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var ile = iconGo.GetComponent<LayoutElement>();
                ile.preferredWidth = 18f; ile.minWidth = 18f; ile.preferredHeight = 18f; ile.minHeight = 18f;

                var left = Line(chip.transform, 12, FontStyle.Bold, Drinks.Tints[k], TextAnchor.MiddleLeft);
                left.horizontalOverflow = HorizontalWrapMode.Overflow;
                var shade = left.gameObject.AddComponent<Shadow>();
                shade.effectColor = new Color(0f, 0f, 0f, 0.6f);
                shade.effectDistance = new Vector2(1f, -1f);
                var tle = left.gameObject.AddComponent<LayoutElement>();
                tle.preferredHeight = 16f; tle.minHeight = 16f;

                DrinkChip[k] = chip;
                DrinkIcon[k] = icon;
                DrinkLeft[k] = left;
                chip.SetActive(false);
            }
            _drinksGo.SetActive(false);
        }

        private static void ShowDrinks(int userId)
        {
            bool any = false;
            for (int k = 0; k < Drinks.Kinds; k++)
            {
                int left;
                bool waiting = Drinks.Left(userId, k, out left) && left > 0;
                if (DrinkChip[k].activeSelf != waiting) DrinkChip[k].SetActive(waiting);
                if (!waiting) continue;
                any = true;
                DrinkLeft[k].text = left.ToString();
                if (!DrinkLeft[k].gameObject.activeSelf) DrinkLeft[k].gameObject.SetActive(true);
                DrinkIcon[k].color = Color.white;
            }
            if (_drinksGo.activeSelf != any) _drinksGo.SetActive(any);
        }

        private static Text Pair(Transform host, Sprite mark, Color32 tint)
        {
            var pairGo = new GameObject("pair", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pairGo.transform.SetParent(host, false);
            var row = pairGo.GetComponent<HorizontalLayoutGroup>();
            row.spacing = 2f;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;

            var markGo = new GameObject("mark", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            markGo.transform.SetParent(pairGo.transform, false);
            var image = markGo.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.sprite = mark != null ? mark : OnlineWindow.Rounded(8);
            if (mark == null || ReferenceEquals(mark, _heart)) image.color = tint;
            var mle = markGo.GetComponent<LayoutElement>();
            mle.preferredWidth = 11f; mle.minWidth = 11f; mle.preferredHeight = 11f; mle.minHeight = 11f;

            var text = Line(pairGo.transform, 9, FontStyle.Bold, tint, TextAnchor.MiddleLeft);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tle = text.gameObject.AddComponent<LayoutElement>();
            tle.preferredHeight = 12f; tle.minHeight = 12f;
            return text;
        }

        internal static Sprite Heart()
        {
            if (_heart != null && _heart.texture != null) return _heart;
            try
            {
                const int side = 48;
                var tex = new Texture2D(side, side, TextureFormat.RGBA32, false);
                var clear = new Color(1f, 1f, 1f, 0f);
                for (int py = 0; py < side; py++)
                    for (int px = 0; px < side; px++)
                    {
                        float x = (px - side * 0.5f + 0.5f) / (side * 0.42f);
                        float y = (py - side * 0.5f + 0.5f) / (side * 0.42f) + 0.13f;
                        float sum = x * x + y * y - 1f;
                        bool solid = sum * sum * sum - x * x * y * y * y <= 0f;
                        tex.SetPixel(px, py, solid ? Color.white : clear);
                    }
                tex.Apply();
                tex.filterMode = FilterMode.Bilinear;
                _heart = Sprite.Create(tex, new Rect(0f, 0f, side, side), new Vector2(0.5f, 0.5f), 100f);
            }
            catch (Exception e) { Plugin.Caught("[fighter] heart: " + e.Message); }
            return _heart;
        }

        private static Sprite Icon(EActionParamIconType type)
        {
            try { return AtlasUtils.GetActionParamIcon(type); }
            catch (Exception e) { Plugin.Caught("[fighter] icon: " + e.Message); return null; }
        }

        private static void Rule(Transform host)
        {
            var go = new GameObject("rule", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var img = go.GetComponent<Image>();
            img.color = WardrobeLook.Edge;
            img.raycastTarget = false;
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 1f; le.minHeight = 1f; le.flexibleWidth = 1f;
        }

        private static Text Line(Transform host, int size, FontStyle style, Color32 color, TextAnchor align)
        {
            var go = new GameObject("text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(host, false);
            var t = go.GetComponent<Text>();
            t.font = FlaskPicker.Font();
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        private static void Fit()
        {
            if (_board == null || _host == null) return;
            float width = _board.rect.width > 0f ? _board.rect.width : BoardW;
            float height = _board.rect.height;
            float hw = _host.rect.width, hh = _host.rect.height;
            var at = _board.anchoredPosition;
            float x = Mathf.Clamp(at.x, 4f, Mathf.Max(4f, hw - width - 4f));
            float y = Mathf.Clamp(at.y, height + 4f, Mathf.Max(height + 4f, hh - 4f));
            if (Mathf.Abs(x - at.x) > 0.5f || Mathf.Abs(y - at.y) > 0.5f) _board.anchoredPosition = new Vector2(x, y);
        }

        private static void Place()
        {
            if (_board == null || _host == null) return;
            float scale = _canvas != null && _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
            float width = _board.rect.width > 0f ? _board.rect.width : BoardW;
            float height = _board.rect.height;
            var mouse = (Vector2)Input.mousePosition;
            float mx = mouse.x / scale, my = mouse.y / scale;
            float hw = _host.rect.width, hh = _host.rect.height;
            float x = mx - width - 22f;
            float y = my + height * 0.5f;
            if (x < 4f)
            {
                x = Mathf.Clamp(mx - width * 0.5f, 4f, hw - width - 4f);
                y = my + 26f + height;
                if (y > hh - 4f) y = my - 26f;
            }
            if (y > hh - 4f) y = hh - 4f;
            if (y - height < 4f) y = height + 4f;
            _board.anchoredPosition = new Vector2(x, y);
        }
    }
}
