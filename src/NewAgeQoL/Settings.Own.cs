using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Settings
    {
        private static void OpenOwn()
        {
            var canvas = CanvasFactory.GenerateCanvas(ECanvasType.ModalWindow);
            _ownCanvas = canvas.gameObject;
            _canvas = canvas;
            _undo.Clear();
            Lives.Clear();
            TintRows.Clear();
            _tintsOpen = false;
            _fitSize = new Vector2(-1f, -1f);
            _fitAt = 0f;

            _win = new GameObject("QoLSettings", typeof(RectTransform));
            _win.transform.SetParent(canvas.transform, false);
            OnlineWindow.Place((RectTransform)_win.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            var dim = new GameObject("dim", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(_win.transform, false);
            OnlineWindow.Place((RectTransform)dim.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            var panelGo = new GameObject("panel", typeof(RectTransform), typeof(Image), typeof(Outline));
            panelGo.transform.SetParent(_win.transform, false);
            _frame = (RectTransform)panelGo.transform;
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            _frame.pivot = new Vector2(0.5f, 0.5f);
            _frame.anchoredPosition = Vector2.zero;
            _frame.sizeDelta = new Vector2(1200f, 800f);
            var pimg = panelGo.GetComponent<Image>();
            pimg.color = WardrobeLook.Window;
            pimg.sprite = OnlineWindow.Rounded(16);
            pimg.type = Image.Type.Sliced;
            var outline = panelGo.GetComponent<Outline>();
            outline.effectColor = WardrobeLook.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var title = OnlineWindow.Label(_frame, _keysMode ? Lang.T("Горячие клавиши") : Lang.T("Настройки мода"), 22, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(20f, -TopH + 6f), new Vector2(-70f, -8f));
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;
            OnlineWindow.MakeCloseButton(_frame, () => Close(revert: false));

            var areaGo = new GameObject("area", typeof(RectTransform), typeof(RectMask2D));
            areaGo.transform.SetParent(_frame, false);
            _area = (RectTransform)areaGo.transform;
            OnlineWindow.Place(_area, Vector2.zero, Vector2.one, new Vector2(0.5f, 1f), new Vector2(16f, BottomH), new Vector2(-16f, -TopH));

            var bodyGo = new GameObject("body", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bodyGo.transform.SetParent(_area, false);
            _body = (RectTransform)bodyGo.transform;
            _body.anchorMin = _body.anchorMax = new Vector2(0.5f, 1f);
            _body.pivot = new Vector2(0.5f, 1f);
            _body.anchoredPosition = Vector2.zero;
            var across = bodyGo.GetComponent<HorizontalLayoutGroup>();
            across.spacing = Gutter;
            across.childAlignment = TextAnchor.UpperLeft;
            across.childControlWidth = true;
            across.childControlHeight = true;
            across.childForceExpandWidth = true;
            across.childForceExpandHeight = false;

            var all = Rows();
            _columns = new RectTransform[Columns(all)];
            for (int i = 0; i < _columns.Length; i++)
            {
                var go = new GameObject("column" + i, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
                go.transform.SetParent(_body, false);
                var down = go.GetComponent<VerticalLayoutGroup>();
                down.spacing = 10f;
                down.childAlignment = TextAnchor.UpperLeft;
                down.childControlWidth = true;
                down.childControlHeight = true;
                down.childForceExpandWidth = true;
                down.childForceExpandHeight = false;
                var le = go.GetComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = 0f;
                _columns[i] = (RectTransform)go.transform;
            }

            var close = Pill(_frame, Lang.T("Закрыть"), WardrobeLook.Accent, WardrobeLook.OnAccent, () => Close(revert: false));
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.sizeDelta = new Vector2(200f, 38f);
            crt.anchoredPosition = new Vector2(0f, 12f);

            var place = new List<Transform>();
            Spread(all, place);
            for (int i = 0; i < all.Count; i++)
            {
                var row = all[i];
                try { AddRow(null, place[i], row); }
                catch (Exception e) { Plugin.Fault("[settings] row '" + (row.Title ?? "?") + "': " + e); }
            }
            Fit();
        }

        private static int Columns(List<RowDef> all)
        {
            if (!_keysMode) return 3;
            int rows = 0;
            foreach (var row in all) rows += row is Header ? 2 : 1;
            return Mathf.Clamp(Mathf.CeilToInt(rows / 26f), 3, 6);
        }

        private static void Spread(List<RowDef> all, List<Transform> place)
        {
            var sections = new List<List<RowDef>>();
            foreach (var row in all)
            {
                if (row is Header || sections.Count == 0) sections.Add(new List<RowDef>());
                sections[sections.Count - 1].Add(row);
            }
            int count = _columns.Length;
            if (_keysMode)
            {
                sections = Slice(sections, count);
                var weights = new List<float>();
                foreach (var section in sections) weights.Add(Blank(section) ? 0f : Weight(section));
                var at = Partition(weights, count);
                Transform last = null;
                for (int s = 0; s < sections.Count; s++)
                {
                    bool more = s > 0 && last != null && at[s] == at[s - 1] && !(sections[s][0] is Header);
                    Transform whole = Blank(sections[s]) ? (Transform)_columns[at[s]] : more ? last : Card(_columns[at[s]]);
                    if (!Blank(sections[s])) last = whole;
                    foreach (var row in sections[s]) place.Add(whole);
                }
                return;
            }
            float total = 0f;
            foreach (var section in sections) total += Weight(section);
            float share = total / count;
            float filled = 0f;
            int column = 0;
            foreach (var section in sections)
            {
                float weight = Weight(section);
                if (column < count - 1 && filled > 0f && filled + weight * 0.5f > share * (column + 1)) column++;
                filled += weight;
                Transform whole = Blank(section) ? (Transform)_columns[column] : Card(_columns[column]);
                foreach (var row in section) place.Add(whole);
            }
        }

        private static List<List<RowDef>> Slice(List<List<RowDef>> sections, int count)
        {
            int total = 0;
            foreach (var section in sections) if (!Blank(section)) total += section.Count + 1;
            int most = Mathf.Max(8, Mathf.CeilToInt(total / (float)Mathf.Max(1, count)));
            var cut = new List<List<RowDef>>();
            foreach (var section in sections)
            {
                if (Blank(section) || section.Count <= most) { cut.Add(section); continue; }
                int pieces = Mathf.CeilToInt(section.Count / (float)most);
                int each = Mathf.CeilToInt(section.Count / (float)pieces);
                for (int from = 0; from < section.Count; from += each)
                    cut.Add(section.GetRange(from, Mathf.Min(each, section.Count - from)));
            }
            return cut;
        }

        private static bool Blank(List<RowDef> section) =>
            section.Count == 1 && section[0] is Header && string.IsNullOrEmpty(section[0].Title);

        private static int[] Partition(List<float> weights, int count)
        {
            int n = weights.Count;
            var sum = new float[n + 1];
            for (int i = 0; i < n; i++) sum[i + 1] = sum[i] + weights[i];
            var best = new float[count + 1, n + 1];
            var cut = new int[count + 1, n + 1];
            for (int j = 0; j <= n; j++) best[1, j] = sum[j];
            for (int k = 2; k <= count; k++)
                for (int j = 0; j <= n; j++)
                {
                    best[k, j] = best[k - 1, j];
                    cut[k, j] = j;
                    for (int i = 0; i < j; i++)
                    {
                        float tallest = Mathf.Max(best[k - 1, i], sum[j] - sum[i]);
                        if (tallest < best[k, j] - 0.001f) { best[k, j] = tallest; cut[k, j] = i; }
                    }
                }
            var at = new int[n];
            int end = n;
            for (int k = count; k >= 2; k--)
            {
                int start = cut[k, end];
                for (int s = start; s < end; s++) at[s] = k - 1;
                end = start;
            }
            return at;
        }

        private static float Weight(List<RowDef> section)
        {
            float n = 1.2f;
            foreach (var row in section) if (!(row is ColorRow)) n += 1f;
            return n;
        }

        private static Transform Card(RectTransform column)
        {
            var go = new GameObject("card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            go.transform.SetParent(column, false);
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(12);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Card;
            back.raycastTarget = false;
            var edge = go.AddComponent<Outline>();
            edge.effectColor = WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);
            var down = go.GetComponent<VerticalLayoutGroup>();
            down.padding = new RectOffset(12, 10, 6, 8);
            down.spacing = 2f;
            down.childAlignment = TextAnchor.UpperLeft;
            down.childControlWidth = true;
            down.childControlHeight = true;
            down.childForceExpandWidth = true;
            down.childForceExpandHeight = false;
            return go.transform;
        }

        private static void OwnRow(Transform container, RowDef def)
        {
            var go = new GameObject("MvlRow", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(container, false);
            var le = go.GetComponent<LayoutElement>();
            if (def is Header)
            {
                bool blank = string.IsNullOrEmpty(def.Title);
                le.minHeight = le.preferredHeight = blank ? 0f : HeadH;
                if (blank) return;
                var head = OnlineWindow.Label(go.transform, def.Title.ToUpperInvariant(), 14, FontStyle.Bold, WardrobeLook.Accent);
                OnlineWindow.Place(head.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
                head.alignment = TextAnchor.MiddleLeft;
                head.raycastTarget = false;
                return;
            }
            if (def is ChatSampleRow)
            {
                ChatSample(go, le);
                return;
            }
            le.minHeight = le.preferredHeight = RowH;

            var label = OnlineWindow.Label(go.transform, def.Title, 13, FontStyle.Normal, WardrobeLook.Body);
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 0f), new Vector2(-(CtrlW + 10f), 0f));
            label.alignment = TextAnchor.MiddleLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = 13;
            label.raycastTarget = false;

            var ctrlGo = new GameObject("KeyBackground", typeof(RectTransform), typeof(Image), typeof(Button));
            ctrlGo.transform.SetParent(go.transform, false);
            var crt = (RectTransform)ctrlGo.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 0.5f);
            crt.pivot = new Vector2(1f, 0.5f);
            crt.sizeDelta = new Vector2(CtrlW, CtrlH);
            crt.anchoredPosition = Vector2.zero;
            var background = ctrlGo.GetComponent<Image>();
            background.sprite = OnlineWindow.Rounded(8);
            background.type = Image.Type.Sliced;
            background.color = WardrobeLook.Button;
            var button = ctrlGo.GetComponent<Button>();
            button.targetGraphic = background;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;

            var value = OnlineWindow.Label(ctrlGo.transform, "", 13, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(value.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), new Vector2(-4f, 0f));
            value.alignment = TextAnchor.MiddleCenter;
            value.raycastTarget = false;

            Fill(go, label, value, background, button, def);
        }

        private static Button Pill(Transform host, string text, Color back, Color ink, Action act)
        {
            var go = new GameObject("close", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(host, false);
            var img = go.GetComponent<Image>();
            img.sprite = OnlineWindow.Rounded(10);
            img.type = Image.Type.Sliced;
            img.color = back;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => act());
            var t = OnlineWindow.Label(go.transform, text, 16, FontStyle.Bold, ink);
            OnlineWindow.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return button;
        }

        private static void Fit()
        {
            if (_frame == null || _body == null || _area == null || _ownCanvas == null) return;
            var root = _ownCanvas.transform as RectTransform;
            if (root == null || root.rect.width < 50f) return;
            if (Time.unscaledTime < _fitAt) return;
            _fitAt = Time.unscaledTime + 0.2f;
            var size = new Vector2(Mathf.Min(MostW, root.rect.width - Margin * 2f), Mathf.Min(MostH, root.rect.height - Margin * 2f));
            if ((_frame.sizeDelta - size).sqrMagnitude > 0.25f) _frame.sizeDelta = size;
            float wide = _area.rect.width;
            float room = _area.rect.height;
            if (wide < 10f || room < 10f) return;
            float scale = _body.localScale.x > 0.01f ? _body.localScale.x : 1f;
            if (Mathf.Abs(_body.sizeDelta.x - wide / scale) > 0.5f)
                _body.sizeDelta = new Vector2(wide / scale, _body.sizeDelta.y);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_body);
            float tall = LayoutUtility.GetPreferredHeight(_body);
            var key = new Vector2(wide * 10000f + room, tall);
            if ((key - _fitSize).sqrMagnitude < 0.25f) return;
            _fitSize = key;
            float want = tall > 1f ? Mathf.Min(1f, room / tall) : 1f;
            _body.localScale = new Vector3(want, want, 1f);
            _body.sizeDelta = new Vector2(wide / want, tall);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_body);
            if (want < 0.999f) Plugin.Trace("[settings] content scaled to " + want.ToString("0.00") + " to fit " + room.ToString("0") + " px");
        }

        private static void SpellIcon(Text label, string key)
        {
            if (label == null || key == null) return;
            int at = key.IndexOf(':');
            if (at <= 0) return;
            string kind = key.Substring(0, at);
            EQuickButtonType type;
            if (kind == "spell") type = EQuickButtonType.SPELL;
            else if (kind == "trick") type = EQuickButtonType.DODGE;
            else if (kind == "skill") type = EQuickButtonType.SKILL;
            else return;
            int id;
            if (!int.TryParse(key.Substring(at + 1), out id)) return;
            Sprite sprite = null;
            try { sprite = AtlasUtils.GetQuickButtonSprite(type, id, 0); }
            catch (System.Exception e) { Plugin.Caught("[settings] icon for " + key + ": " + e.Message); }
            if (sprite == null) return;
            const float size = 26f;
            var go = new GameObject("QoLSpellIcon", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            var row = label.transform.parent;
            if (row != null && row.GetComponent<HorizontalLayoutGroup>() != null)
            {
                const float gap = 8f;
                float tall = Mathf.Max(size, ((RectTransform)row).rect.height);
                var holder = new GameObject("QoLSpellIconSlot", typeof(RectTransform));
                holder.transform.SetParent(row, false);
                holder.transform.SetSiblingIndex(label.transform.GetSiblingIndex());
                ((RectTransform)holder.transform).sizeDelta = new Vector2(size + gap, tall);
                var le = holder.AddComponent<LayoutElement>();
                le.minWidth = le.preferredWidth = size + gap;
                le.minHeight = le.preferredHeight = tall;
                le.flexibleWidth = 0f;
                le.flexibleHeight = 1f;
                go.transform.SetParent(holder.transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, -4f);
            }
            else
            {
                go.transform.SetParent(label.transform, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(1f, 0.5f);
                rt.anchoredPosition = new Vector2(-4f, 0f);
                var lrt = label.rectTransform;
                lrt.offsetMin = new Vector2(lrt.offsetMin.x + size + 6f, lrt.offsetMin.y);
            }
            rt.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        private static void AddRow(GameObject rowPrefab, Transform container, RowDef def)
        {
            OwnRow(container, def);
        }

        private static void Fill(GameObject go, Text label, Text value, Image background, Button button, RowDef def)
        {
            if (def is BoolRow b)
            {
                Remember(b.Cfg);
                SetSwitch(value, b.Cfg.Value);
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() =>
                    {
                        b.Cfg.Value = !b.Cfg.Value;
                        SetSwitch(value, b.Cfg.Value);
                    });
                }
                return;
            }

            if (def is SliderRow sl)
            {
                Remember(sl.Cfg);
                if (background == null || value == null) return;
                if (button != null) UnityEngine.Object.DestroyImmediate(button);
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var slider = MakeSlider(background, sl.Min, sl.Max, sl.Cfg.Value);
                if (slider != null && sl.Mark.HasValue) Notch(slider, Mathf.InverseLerp(sl.Min, sl.Max, sl.Mark.Value));
                value.gameObject.SetActive(false);
                if (slider != null)
                {
                    slider.onValueChanged.AddListener(v =>
                    {
                        sl.Cfg.Value = v;
                        if (Plugin.CfgVerbose != null && Plugin.CfgVerbose.Value)
                            Plugin.Trace("[settings] " + def.Title + " = " + v.ToString("0.00", ci));
                        if (sl.OnChange != null) sl.OnChange(v);
                    });
                }
                return;
            }

            if (def is CycleRow cyc)
            {
                Remember(cyc.Cfg);
                if (value == null) return;
                value.text = cyc.Name(cyc.Cfg.Value);
                value.resizeTextForBestFit = true;
                value.resizeTextMinSize = 8;
                value.resizeTextMaxSize = value.fontSize;
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    var val = value;
                    button.onClick.AddListener(() =>
                    {
                        cyc.Cfg.Value = ((cyc.Cfg.Value % cyc.Count) + 1) % cyc.Count;
                        val.text = cyc.Name(cyc.Cfg.Value);
                    });
                }
                return;
            }

            if (def is ActionRow act)
            {
                if (value == null) return;
                value.text = act.ButtonText;
                value.resizeTextForBestFit = true;
                value.resizeTextMinSize = 8;
                value.resizeTextMaxSize = value.fontSize;
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => act.Do());
                }
                if (act.TitleNow != null && act.ButtonNow != null) Lives.Add((label, value, act));
                return;
            }

            if (def is KeyRow kr)
            {
                Remember(kr.Cfg);
                if (background == null || value == null) return;
                value.text = KeyName(kr.Cfg.Value);
                value.resizeTextForBestFit = true;
                value.resizeTextMinSize = 8;
                value.resizeTextMaxSize = value.fontSize;
                value.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => StartCapture(kr.Cfg, background, value, button));
                }
                return;
            }



            if (def is HotRow hot)
            {
                SpellIcon(label, hot.Key);
                if (background == null || value == null) return;
                value.text = Hotkeys.Text(Hotkeys.Of(hot.Key));
                value.resizeTextForBestFit = true;
                value.resizeTextMinSize = 8;
                value.resizeTextMaxSize = value.fontSize;
                value.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => Hotkeys.Begin(hot.Key, value));
                }
                return;
            }

            if (def is ColorRow tone)
            {
                Remember(tone.Kind.Cfg);
                TintRows.Add(go);
                go.SetActive(_tintsOpen);
                if (value == null) return;
                ChatColors.Show(value, tone.Kind);
                if (background != null) background.color = WardrobeLook.Field;
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    var swatch = value;
                    button.onClick.AddListener(() => ChatColors.Pick(tone.Kind, _frame,
                        () => ChatColors.Show(swatch, tone.Kind)));
                }
                return;
            }

            if (def is PickRow pick)
            {
                Remember(pick.ByName);
                Remember(pick.ById);
                if (value != null) value.text = pick.Display();
                if (button != null)
                {
                    button.onClick.RemoveAllListeners();
                    var val = value;
                    button.onClick.AddListener(() => FlaskPicker.Open(pick.ByName, pick.ById, pick.Title,
                        () => { if (val != null) val.text = pick.Display(); }));
                }
                return;
            }

            var row = (ValueRow)def;
            if (row.Remember != null) row.Remember();
            if (value != null) value.text = row.Get();

            if (background == null || value == null) return;
            if (button != null) UnityEngine.Object.DestroyImmediate(button);

            var input = background.gameObject.AddComponent<InputField>();
            input.targetGraphic = background;
            input.textComponent = value;
            input.lineType = InputField.LineType.SingleLine;
            value.text = row.Get();
            input.SetTextWithoutNotify(row.Get());
            input.onEndEdit.AddListener(v =>
            {
                row.Set(v);
                string now = row.Get();
                input.SetTextWithoutNotify(now);
                value.text = now;
            });
        }

        private static Slider MakeSlider(Image background, float min, float max, float current)
        {
            background.color = new Color(0f, 0f, 0f, 0f);
            var sgo = new GameObject("MvlSlider", typeof(RectTransform), typeof(Image), typeof(Slider));
            sgo.transform.SetParent(background.transform, false);
            var srt = (RectTransform)sgo.transform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(2f, -3f); srt.offsetMax = new Vector2(-2f, 3f);
            var hit = sgo.GetComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;

            var track = new GameObject("track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(sgo.transform, false);
            var trt = (RectTransform)track.transform;
            trt.anchorMin = new Vector2(0f, 0.5f); trt.anchorMax = new Vector2(1f, 0.5f); trt.pivot = new Vector2(0.5f, 0.5f);
            trt.offsetMin = new Vector2(8f, -4f); trt.offsetMax = new Vector2(-8f, 4f);
            var trackImg = track.GetComponent<Image>();
            trackImg.sprite = null;
            trackImg.type = Image.Type.Simple;
            trackImg.color = WardrobeLook.Field;
            trackImg.raycastTarget = false;

            var fillArea = new GameObject("fillArea", typeof(RectTransform));
            fillArea.transform.SetParent(track.transform, false);
            var fart = (RectTransform)fillArea.transform;
            fart.anchorMin = Vector2.zero; fart.anchorMax = Vector2.one; fart.offsetMin = Vector2.zero; fart.offsetMax = Vector2.zero;
            var fill = new GameObject("fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            var frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var fillImg = fill.GetComponent<Image>();
            fillImg.sprite = null;
            fillImg.type = Image.Type.Simple;
            fillImg.color = WardrobeLook.Accent;
            fillImg.raycastTarget = false;

            var slide = new GameObject("handleArea", typeof(RectTransform));
            slide.transform.SetParent(sgo.transform, false);
            var art = (RectTransform)slide.transform;
            art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one;
            art.offsetMin = new Vector2(8f, 0f); art.offsetMax = new Vector2(-8f, 0f);
            var handle = new GameObject("handle", typeof(RectTransform));
            handle.transform.SetParent(slide.transform, false);
            var hrt = (RectTransform)handle.transform;
            hrt.anchorMin = new Vector2(0f, 0f); hrt.anchorMax = new Vector2(0f, 1f);
            hrt.sizeDelta = new Vector2(16f, 0f);
            var knob = new GameObject("knob", typeof(RectTransform), typeof(Image));
            knob.transform.SetParent(handle.transform, false);
            var krt = (RectTransform)knob.transform;
            krt.anchorMin = krt.anchorMax = krt.pivot = new Vector2(0.5f, 0.5f);
            krt.sizeDelta = new Vector2(16f, 16f);
            var handleImg = knob.GetComponent<Image>();
            handleImg.sprite = OnlineWindow.Rounded(8);
            handleImg.type = Image.Type.Sliced;
            handleImg.color = WardrobeLook.Bright;
            handleImg.raycastTarget = true;

            var slider = sgo.GetComponent<Slider>();
            slider.fillRect = frt;
            slider.handleRect = hrt;
            slider.targetGraphic = handleImg;
            var colors = slider.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.9f, 0.7f, 1f);
            colors.pressedColor = WardrobeLook.Accent;
            slider.colors = colors;
            slider.direction = Slider.Direction.LeftToRight;
            slider.wholeNumbers = false;
            slider.minValue = min; slider.maxValue = max;
            slider.SetValueWithoutNotify(current);
            slider.interactable = true;
            return slider;
        }

        private static void Notch(Slider slider, float at)
        {
            var track = slider.transform.Find("track");
            if (track == null) return;
            var go = new GameObject("notch", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(track, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(at, 0.5f);
            rt.anchorMax = new Vector2(at, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(2f, 16f);
            rt.anchoredPosition = Vector2.zero;
            var line = go.GetComponent<Image>();
            line.color = WardrobeLook.Bright;
            line.raycastTarget = false;
        }
    }
}
