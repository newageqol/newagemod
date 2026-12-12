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
        private static RectTransform Clickable(RectTransform host, string name, float high, Action click)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            go.GetComponent<LayoutElement>().preferredHeight = high;
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Tab;
            var button = go.GetComponent<Button>();
            button.targetGraphic = back;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                try { click(); }
                catch (Exception e) { Plugin.Warn("[craft] click: " + e.Message); }
            });
            return (RectTransform)go.transform;
        }

        private static RectTransform Plain(RectTransform host, string name, float high)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            go.GetComponent<LayoutElement>().preferredHeight = high;
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Tab;
            back.raycastTarget = false;
            return (RectTransform)go.transform;
        }

        private static void Spacer(RectTransform host, float high)
        {
            var go = new GameObject("gap", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            go.GetComponent<LayoutElement>().preferredHeight = high;
        }

        private static void Note(RectTransform host, string text)
        {
            var label = Say(host, text, 14, FontStyle.Normal, WardrobeLook.Faint, TextAnchor.MiddleCenter);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;
        }

        private static void Remark(RectTransform host, string text)
        {
            var go = new GameObject("remark", typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(host, false);
            var vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 8, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var label = Say(go.transform, text, 13, FontStyle.Normal, WardrobeLook.Faint, TextAnchor.UpperLeft);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private static void Icon(RectTransform host, string image, float x, float y, float size, int rarity, int thing)
        {
            var frame = Wardrobe.Box(host, "icon", x, y, size, size, WardrobeLook.Field, 6);
            frame.GetComponent<Image>().raycastTarget = thing > 0;
            if (thing > 0) frame.gameObject.AddComponent<CraftHover>().Id = thing;
            var edge = frame.gameObject.AddComponent<Outline>();
            edge.effectColor = WardrobeData.RarityColor(rarity);
            edge.effectDistance = new Vector2(1f, -1f);
            var picGo = new GameObject("pic", typeof(RectTransform), typeof(Image));
            picGo.transform.SetParent(frame, false);
            OnlineWindow.Place((RectTransform)picGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var pic = picGo.GetComponent<Image>();
            pic.preserveAspect = true;
            pic.raycastTarget = false;
            pic.enabled = false;
            if (!string.IsNullOrEmpty(image)) Pics.Add(new Pic { Image = pic, Name = image });
        }

        private static void Icons()
        {
            foreach (var one in Pics)
            {
                if (one.Image == null) continue;
                if (one.Image.enabled && !Quickslots.Faded(one.Image.sprite)) continue;
                var sprite = WardrobeIcons.Get(one.Name);
                one.Image.sprite = sprite;
                one.Image.enabled = sprite != null;
            }
        }

        internal static void EnterNote(Func<string> text)
        {
            _hoverId = -1;
            _hoverNote = text;
            _hoverAt = Time.unscaledTime + 0.3f;
        }

        internal static void LeaveNote(Func<string> text)
        {
            if (_hoverId != -1 || _hoverNote != text) return;
            _hoverId = 0;
            _hoverNote = null;
            _tipFor = 0;
            if (_tip != null) _tip.SetActive(false);
        }

        internal static void Enter(int thing)
        {
            _hoverId = thing;
            _hoverAt = Time.unscaledTime + 0.3f;
        }

        internal static void Leave(int thing)
        {
            if (_hoverId != thing) return;
            _hoverId = 0;
            _tipFor = 0;
            if (_tip != null) _tip.SetActive(false);
        }

        private static void Tip()
        {
            if (_canvasGo == null) return;
            if (_hoverId == 0)
            {
                if (_tip != null && _tip.activeSelf) _tip.SetActive(false);
                return;
            }
            if (Time.unscaledTime < _hoverAt) return;
            if (_tip == null) BuildTip();
            if (_hoverId < 0)
            {
                _tipFor = -1;
                string note = _hoverNote != null ? _hoverNote() : "";
                if (_tipText.text != note) _tipText.text = note;
            }
            else if (_tipFor != _hoverId)
            {
                int thing = _hoverId;
                _tipFor = thing;
                _tipText.text = TipTitle(thing) + "\n<color=#747b85>" + global::NewAgeQoL.Lang.T("загружаю…") + "</color>";
                Ask(thing);
            }
            if (!_tip.activeSelf) _tip.SetActive(true);
            Follow();
        }

        private static void BuildTip()
        {
            _tip = new GameObject("tip", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _tip.transform.SetParent(_canvasGo.transform, false);
            var rt = (RectTransform)_tip.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 1f);
            var back = _tip.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(10);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Popup;
            back.raycastTarget = false;
            var edge = _tip.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);
            var vlg = _tip.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 10, 12);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = _tip.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            rt.sizeDelta = new Vector2(340f, 60f);
            _tipText = Say(_tip.transform, "", 14, FontStyle.Normal, WardrobeLook.Body, TextAnchor.UpperLeft);
            _tipText.supportRichText = true;
            _tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tipText.verticalOverflow = VerticalWrapMode.Overflow;
            _tip.SetActive(false);
        }

        private static void Follow()
        {
            var rt = (RectTransform)_tip.transform;
            rt.SetAsLastSibling();
            var host = (RectTransform)_canvasGo.transform;
            Vector2 point;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(host, Input.mousePosition, null, out point)) return;
            var size = rt.rect.size;
            var half = host.rect.size * 0.5f;
            float x = point.x + 18f;
            float y = point.y - 18f;
            if (x + size.x > half.x - 8f) x = point.x - 18f - size.x;
            if (y - size.y < -half.y + 8f) y = -half.y + 8f + size.y;
            rt.anchoredPosition = new Vector2(x, y);
        }

        private static string TipTitle(int thing)
        {
            var info = RecipeData.Thing(thing);
            int rarity = info != null ? info.Rarity : 0;
            return "<b><size=16><color=#" + ColorUtility.ToHtmlStringRGB(WardrobeData.RarityColor(rarity)) + ">" + global::NewAgeQoL.Lang.Game(RecipeData.ThingName(thing)) + "</color></size></b>";
        }

        private static void Ask(int thing)
        {
            try
            {
                var cache = DependencyContainer.GetContainer()?.Resolve<GeneralThingInfoDescriptionManager>();
                if (cache == null) return;
                cache.Get(thing, about =>
                {
                    try
                    {
                        if (_tipText == null || _tipFor != thing || about == null) return;
                        _tipText.text = About(thing, about);
                    }
                    catch (Exception e) { Plugin.Caught("[craft] tooltip " + thing + ": " + e.Message); }
                });
            }
            catch (Exception e) { Plugin.Caught("[craft] tooltip " + thing + ": " + e.Message); }
        }

        private static string About(int thing, IGeneralThingInfoDescription about)
        {
            var text = new System.Text.StringBuilder(TipTitle(thing));
            var head = new List<string>();
            string kind = Lang("thingsubtypes.thingsubtype" + (int)about.ThingSubType + ".name");
            if (kind != null) head.Add(kind);
            string rare = WardrobeData.RarityName((int)about.Rarity);
            if (!string.IsNullOrEmpty(rare)) head.Add(rare);
            if (head.Count > 0) text.Append("\n<color=#acb3bd>").Append(string.Join(" · ", head.ToArray())).Append("</color>");

            var need = new List<string>();
            if (about.Level.HasValue) need.Add((Lang("things.level") ?? global::NewAgeQoL.Lang.T("Уровень")) + ": " + about.Level.Value);
            var classes = ERPGClassExtension.DecodeClassMask(about.PreferableClassMask);
            if (classes != null && classes.Count > 0)
            {
                var names = new List<string>();
                foreach (var one in classes) names.Add(Lang("character.params.class." + (int)one) ?? one.ToString());
                need.Add((Lang("character.params.class_label") ?? global::NewAgeQoL.Lang.T("Класс")) + ": " + string.Join(", ", names.ToArray()));
            }
            if (about.MaxDurability.HasValue) need.Add((Lang("things.durability") ?? global::NewAgeQoL.Lang.T("Прочность")) + ": " + about.MaxDurability.Value);
            if (need.Count > 0) text.Append("\n\n").Append(string.Join("\n", need.ToArray()));

            var p = about.AddedParams;
            if (p != null)
            {
                var stats = new List<string>();
                Stat(stats, "character.params.name.strength", p.Strength);
                Stat(stats, "character.params.name.reaction", p.Reaction);
                Stat(stats, "character.params.name.constitution", p.Constitution);
                Stat(stats, "character.params.name.dexterity", p.Dexterity);
                Stat(stats, "character.params.name.intelligence", p.Intelligence);
                Stat(stats, "character.params.name.wisdom", p.Wisdom);
                Stat(stats, "character.params.name.luck", p.Luck);
                Stat(stats, "character.params.name.stamina", p.AddStamina);
                Stat(stats, "things.armor.armor", p.Armor);
                Stat(stats, "character.params.name.protection.astral", p.AstralMagicProtection);
                Stat(stats, "character.params.name.protection.black", p.BlackMagicProtection);
                Stat(stats, "character.params.name.protection.white", p.WhiteMagicProtection);
                if (p.MinDamage.HasValue && p.MaxDamage.HasValue)
                    stats.Add((Lang("things.damage") ?? global::NewAgeQoL.Lang.T("Урон")) + ": <b>" + p.MinDamage.Value + "–" + p.MaxDamage.Value + "</b>");
                if (p.Range.HasValue) stats.Add((Lang("things.range") ?? global::NewAgeQoL.Lang.T("Дальность")) + ": <b>" + p.Range.Value + "</b>");
                if (stats.Count > 0) text.Append("\n\n").Append(string.Join("\n", stats.ToArray()));
            }

            string desc = about.Description;
            if (!string.IsNullOrEmpty(desc))
            {
                desc = desc.Trim();
                if (desc.Length > 400) desc = desc.Substring(0, 399).TrimEnd() + "…";
                text.Append("\n\n<color=#acb3bd>").Append(desc).Append("</color>");
            }
            return text.ToString();
        }

        private static void Stat(List<string> list, string key, int? value)
        {
            if (!value.HasValue || value.Value == 0) return;
            int v = value.Value;
            string color = v > 0 ? "#7ed68a" : "#f07a6e";
            list.Add((Lang(key) ?? key) + ": <color=" + color + "><b>" + (v > 0 ? "+" : "") + v + "</b></color>");
        }

        private static string Lang(string key)
        {
            try
            {
                string text = ResourceStrings.GetString(key);
                return string.IsNullOrEmpty(text) || text == key ? null : text;
            }
            catch { return null; }
        }

        private static void Prune()
        {
            Pics.RemoveAll(p => p.Image == null);
        }

        private static void Clear(RectTransform host)
        {
            for (int i = host.childCount - 1; i >= 0; i--)
            {
                var old = host.GetChild(i).gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                UnityEngine.Object.Destroy(old);
            }
        }

        private static void Fit(Text text, int least, int most)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = least;
            text.resizeTextMaxSize = most;
        }

        private static Text Say(Transform host, string text, int size, FontStyle style, Color color, TextAnchor anchor)
        {
            var label = OnlineWindow.Label(host, text, size, style, color);
            label.alignment = anchor;
            label.raycastTarget = false;
            return label;
        }
    }

    internal sealed class CraftHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal int Id;

        public void OnPointerEnter(PointerEventData data) => CraftCalc.Enter(Id);

        public void OnPointerExit(PointerEventData data) => CraftCalc.Leave(Id);

        private void OnDisable() => CraftCalc.Leave(Id);
    }

    internal sealed class CraftNote : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Func<string> Text;

        public void OnPointerEnter(PointerEventData data) => CraftCalc.EnterNote(Text);

        public void OnPointerExit(PointerEventData data) => CraftCalc.LeaveNote(Text);

        private void OnDisable() => CraftCalc.LeaveNote(Text);
    }

    internal sealed class CraftCalcTicker : MonoBehaviour
    {
        private void Update()
        {
            try { CraftCalc.Tick(); }
            catch (Exception e) { Plugin.Warn("[craft] tick: " + e.Message); }
        }
    }
}
