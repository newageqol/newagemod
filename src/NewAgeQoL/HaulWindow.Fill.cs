using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class HaulWindow
    {
        private const float CardH = 74f;
        private const float RowH = 46f;
        private static readonly List<KeyValuePair<Image, string>> Pics = new List<KeyValuePair<Image, string>>();

        private static void Fill()
        {
            if (_rows == null) return;
            _seen = Haul.Version;
            for (int i = _rows.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_rows.GetChild(i).gameObject);
            Pics.Clear();
            bool pvp = _side == 1;
            var mob = Haul.Total(_period, false);
            var duel = Haul.Total(_period, true);
            SideText(0, Lang.F("Монстры · {0}", Big(mob.Fights)));
            SideText(1, Lang.F("Игроки · {0}", Big(duel.Fights)));
            for (int i = 0; i < Sides.Count; i++) Mark(Sides[i], i == _side, true);
            for (int i = 0; i < Periods.Count; i++) Mark(Periods[i], i == _period, false);
            Clock();
            if (pvp) Duels(duel);
            else Monsters(mob);
            Repaint();
        }

        private static void SideText(int i, string text)
        {
            if (i >= Sides.Count || Sides[i] == null) return;
            var t = Sides[i].GetComponentInChildren<Text>();
            if (t != null) t.text = text;
        }

        private static void Monsters(Haul.Sum sum)
        {
            double hours = Haul.PlayedOf(sum).TotalHours;
            var row = Row("cards", CardH, 8f);
            Card(row, Lang.T("Боёв"), Big(sum.Fights), sum.Fights > 0 ? Lang.F("{0} побед · {1}%", Big(sum.Wins), Percent(sum.Wins, sum.Fights)) : "—", WardrobeLook.Good);
            Card(row, Lang.T("Опыт"), Big(sum.Exp), sum.Fights > 0 ? Lang.F("+ {0} за бой", Big(sum.Exp / sum.Fights)) : "—", WardrobeLook.Label);
            Card(row, Lang.T("Таллы"), Money(sum.Cash), hours >= 1.0 / 12.0 ? Lang.F("≈ {0} в час", Money(sum.Cash / hours)) : "—", WardrobeLook.Label);
            long dropped = sum.Dropped;
            string tail = dropped > 0 ? Lang.F("всего {0}", Big(dropped)) : "";
            Head(Lang.T("Что выпало"), tail);
            Drops(sum, hours);
            Note(Lang.T("Обломки монолитов и мемориалов не учитываются"));
            if (sum.Mobs.Count == 0) return;
            Head(Lang.T("Каких монстров бил"), "");
            var mobs = new List<KeyValuePair<string, long>>(sum.Mobs);
            mobs.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (var one in mobs) Line(one.Key, "× " + Big(one.Value), WardrobeLook.Body);
        }

        private static void Duels(Haul.Sum sum)
        {
            double hours = Haul.PlayedOf(sum).TotalHours;
            long lost = sum.Fights - sum.Wins;
            string rate = sum.Fights > 0 ? Math.Round(sum.Wins * 100.0 / sum.Fights) + "%" : "—";
            Cards(
                Lang.T("Боёв"), Big(sum.Fights), "", WardrobeLook.Label,
                Lang.T("Процент побед"), rate, "", WardrobeLook.Label);
            Cards(
                Lang.T("Побед"), Big(sum.Wins), "", WardrobeLook.Label,
                Lang.T("Поражений"), Big(lost), "", WardrobeLook.Label);
            Head(Lang.T("Что выпало"), sum.Dropped > 0 ? Lang.F("всего {0}", Big(sum.Dropped)) : "");
            Drops(sum, hours);
            Note(Lang.T("Обломки монолитов и мемориалов не учитываются"));
        }

        private static void Cards(string l1, string v1, string s1, Color c1, string l2, string v2, string s2, Color c2)
        {
            var row = Row("cards", CardH, 8f);
            Card(row, l1, v1, s1, c1);
            Card(row, l2, v2, s2, c2);
        }

        private static void Card(Transform row, string label, string value, string sub, Color subColor)
        {
            var go = Box(row, "card", WardrobeLook.Card, 8);
            go.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var top = Say(go.transform, label.ToUpperInvariant(), 11, FontStyle.Normal, WardrobeLook.Label);
            Pin(top, 12f, 10f, 16f);
            var mid = Say(go.transform, value, 24, FontStyle.Bold, WardrobeLook.Bright);
            Pin(mid, 12f, 26f, 28f);
            mid.text = value.Replace(' ', '\u00A0');
            Shrink(mid, 12);
            var low = Say(go.transform, sub, 12, FontStyle.Normal, subColor);
            Pin(low, 12f, 54f, 16f);
            low.text = sub.Replace(' ', '\u00A0');
            Shrink(low, 8);
        }

        private static void Head(string title, string tail)
        {
            var row = Row("head", 26f, 0f);
            var a = Say(row, title, 14, FontStyle.Bold, WardrobeLook.Bright);
            a.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            a.alignment = TextAnchor.LowerLeft;
            var b = Say(row, tail, 12, FontStyle.Normal, WardrobeLook.Label);
            b.alignment = TextAnchor.LowerRight;
            b.gameObject.AddComponent<LayoutElement>().preferredWidth = 200f;
        }

        private static void Faint(string text)
        {
            var row = Row("faint", 24f, 0f);
            var t = Say(row, text, 13, FontStyle.Normal, WardrobeLook.Faint);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private static void Note(string text)
        {
            var row = Row("note", 18f, 0f);
            var t = Say(row, text, 11, FontStyle.Italic, WardrobeLook.Faint);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            t.alignment = TextAnchor.MiddleLeft;
        }

        private static void Drops(Haul.Sum sum, double hours)
        {
            if (sum.Items.Count == 0) { Faint(Lang.T("Пока ничего не выпало")); return; }
            var items = new List<Haul.Thing>(sum.Items.Values);
            items.Sort((a, b) => b.Count.CompareTo(a.Count));
            long most = Math.Max(1L, items[0].Count);
            foreach (var one in items)
            {
                Color tint = one.Rarity > 0 ? (Color)WardrobeData.RarityColor(one.Rarity) : WardrobeLook.Body;
                var go = Box(_rows, "item", WardrobeLook.Card, 6);
                var le = go.AddComponent<LayoutElement>();
                le.preferredHeight = le.minHeight = RowH;
                var frame = Box(go.transform, "frame", WardrobeLook.Field, 6);
                var frt = (RectTransform)frame.transform;
                frt.anchorMin = frt.anchorMax = new Vector2(0f, 0.5f);
                frt.pivot = new Vector2(0f, 0.5f);
                frt.sizeDelta = new Vector2(36f, 36f);
                frt.anchoredPosition = new Vector2(5f, 0f);
                var edge = frame.AddComponent<Outline>();
                edge.effectColor = tint;
                edge.effectDistance = new Vector2(1.5f, -1.5f);
                var picGo = new GameObject("pic", typeof(RectTransform), typeof(Image));
                picGo.transform.SetParent(frame.transform, false);
                OnlineWindow.Place((RectTransform)picGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
                var pic = picGo.GetComponent<Image>();
                pic.preserveAspect = true;
                pic.raycastTarget = false;
                pic.enabled = false;
                if (!string.IsNullOrEmpty(one.Image)) Pics.Add(new KeyValuePair<Image, string>(pic, one.Image));
                var name = Say(go.transform, Haul.NameOf(one.Id), 14, FontStyle.Normal, tint);
                OnlineWindow.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(50f, -2f), new Vector2(-96f, -4f));
                name.alignment = TextAnchor.LowerLeft;
                var track = Box(go.transform, "track", new Color(1f, 1f, 1f, 0.06f), 3);
                OnlineWindow.Place((RectTransform)track.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 1f), new Vector2(50f, -10f), new Vector2(-96f, -4f));
                var bar = Box(track.transform, "bar", new Color(tint.r, tint.g, tint.b, 0.75f), 3);
                var brt = (RectTransform)bar.transform;
                brt.anchorMin = Vector2.zero;
                brt.anchorMax = new Vector2(Mathf.Max(0.03f, one.Count / (float)most), 1f);
                brt.offsetMin = brt.offsetMax = Vector2.zero;
                var count = Say(go.transform, "× " + Big(one.Count), 15, FontStyle.Bold, WardrobeLook.Bright);
                OnlineWindow.Place(count.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-92f, 0f), new Vector2(-12f, 0f));
                count.alignment = TextAnchor.MiddleRight;
            }
        }

        private static void Line(string left, string right, Color color)
        {
            var go = Box(_rows, "line", WardrobeLook.Card, 6);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = 32f;
            var a = Say(go.transform, left, 14, FontStyle.Normal, color);
            OnlineWindow.Place(a.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(-110f, 0f));
            a.alignment = TextAnchor.MiddleLeft;
            var b = Say(go.transform, right, 14, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(b.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-108f, 0f), new Vector2(-12f, 0f));
            b.alignment = TextAnchor.MiddleRight;
        }

        private static void Repaint()
        {
            foreach (var pic in Pics)
            {
                var image = pic.Key;
                if (image == null || (image.enabled && !Quickslots.Faded(image.sprite))) continue;
                var sprite = WardrobeIcons.Get(pic.Value);
                if (sprite == null || Quickslots.Faded(sprite)) continue;
                image.sprite = sprite;
                image.enabled = true;
            }
        }

        private static Transform Row(string name, float height, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(_rows, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = le.minHeight = height;
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;
            return go.transform;
        }

        private static GameObject Box(Transform host, string name, Color color, int radius)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(host, false);
            var img = go.GetComponent<Image>();
            img.sprite = radius < 8 ? OnlineWindow.RoundedExact(Math.Max(2, radius)) : OnlineWindow.Rounded(radius);
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static Text Say(Transform host, string text, int size, FontStyle style, Color color)
        {
            var t = OnlineWindow.Label(host, text, size, style, color);
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.alignment = TextAnchor.MiddleLeft;
            return t;
        }

        private static void Shrink(Text t, int least)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = least;
            t.resizeTextMaxSize = t.fontSize;
        }

        private static void Pin(Text t, float x, float top, float h)
        {
            OnlineWindow.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(x, -top - h), new Vector2(-x, -top));
        }

        private static int Percent(long part, long whole) => whole > 0 ? (int)Math.Round(part * 100.0 / whole) : 0;

        internal static string Big(long value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", " ");

        private static string Money(double value) => value.ToString("#,0.00", CultureInfo.InvariantCulture).Replace(",", " ").Replace(".", ",");

        private static string Paint(string text, Color color) => "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
    }
}
