using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Transport.Messages.Common.User;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class ScoutView
    {
        private const string PanelName = "QoLScoutWindow";
        private const float Pad = 10f;
        private const float Gap = 4f;
        private const float MinWide = 560f;
        private const int LootColumns = 8;
        private static readonly Color Foe = new Color32(240, 64, 52, 255);
        private static readonly Color FoeBack = new Color32(120, 22, 18, 255);
        private static ScoutingDialog _shaped;

        internal static bool Shaped(ScoutingDialog box) => box != null && ReferenceEquals(box, _shaped);

        internal static void Born(ScoutingDialog box, ScoutingDialogParams args)
        {
            if (box == null || args == null || Plugin.Instance == null) return;
            Plugin.Instance.StartCoroutine(Later(box, args));
        }

        private static IEnumerator Later(ScoutingDialog box, ScoutingDialogParams args)
        {
            yield return null;
            try { Shape(box, args); }
            catch (Exception e) { Plugin.Caught("[scout] window: " + e.Message); }
        }

        private static T Get<T>(ScoutingDialog box, string name) where T : class
        {
            return AccessTools.Field(typeof(ScoutingDialog), name)?.GetValue(box) as T;
        }

        private static void Shape(ScoutingDialog box, ScoutingDialogParams args)
        {
            if (box == null || !box.isActiveAndEnabled || box.transform.Find(PanelName) != null) return;
            var root = box.transform as RectTransform;
            var man = Get<ScoutingWidgetManager>(box, "ScoutingWidgetManager");
            var loot = Get<DialogDescriptionItemWidgetManager>(box, "items");
            var attack = box.GetAttackButton();
            if (root == null || man == null || attack == null) { Plugin.Trace("[scout] window parts not found"); return; }
            Dump(root);

            var foes = new List<GameObject>();
            foreach (var w in man.Widgets) if (w != null) foes.Add(w.gameObject);
            var drops = new List<GameObject>();
            if (loot != null) foreach (var w in loot.Widgets) if (w != null) drops.Add(w.gameObject);
            int people = (args.opponent != null ? 1 : 0) + (args.teammates != null ? args.teammates.Count : 0);
            var names = new List<string>();
            for (int i = 0; i < people && i < foes.Count; i++) names.Add(Login(i, args));

            var panel = Panel(root, names.Count > 0);
            var title = Get<Text>(box, "HeaderCaptionText");
            Head(panel, title != null && !string.IsNullOrEmpty(title.text) ? title.text : Lang.T("Разведка"), box);
            if (names.Count > 0) Alarm(panel, names);
            Caption(panel, Lang.T("Противники"));
            Grid(panel, "foes", foes, 5, 120f);
            for (int i = 0; i < people && i < foes.Count; i++) Mark(foes[i]);

            bool attacking = args.ShowType == ScoutingDialogParams.ShowDialogType.Attack;
            if (attacking)
            {
                Danger(panel, box);
                Reward(panel, box);
            }
            if (drops.Count > 0)
            {
                var lootTitle = Get<Text>(box, "LootCaptionText");
                Caption(panel, lootTitle != null && !string.IsNullOrEmpty(lootTitle.text) ? lootTitle.text.TrimEnd(':', ' ') : Lang.T("Возможная добыча"));
                Grid(panel, "loot", drops, LootColumns, 64f);
            }
            var label = Get<Text>(box, "AttackButtonText");
            Bottom(panel, label != null && !string.IsNullOrEmpty(label.text) ? label.text : Lang.T("Атаковать"), attack, attacking);

            Hide(root, panel);
            _shaped = box;
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            Plugin.Trace("[scout] own window: " + foes.Count + " foes, " + drops.Count + " loot, players " + names.Count);
        }

        private static string Login(int index, ScoutingDialogParams args)
        {
            UserRowInfoMessage one = null;
            if (args.opponent != null)
            {
                if (index == 0) one = args.opponent;
                index--;
            }
            if (one == null && args.teammates != null && index >= 0 && index < args.teammates.Count) one = args.teammates[index];
            return one != null ? one.Login + " [" + one.Level + "]" : "?";
        }

        internal static RectTransform Panel(RectTransform root, bool alarm)
        {
            var go = new GameObject(PanelName, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter), typeof(LayoutElement));
            go.transform.SetParent(root, false);
            go.transform.SetAsLastSibling();
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(16);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Window;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = alarm ? Foe : WardrobeLook.Edge;
            edge.effectDistance = alarm ? new Vector2(3f, -3f) : new Vector2(1f, -1f);
            var stack = go.GetComponent<VerticalLayoutGroup>();
            stack.padding = new RectOffset((int)Pad, (int)Pad, 6, (int)Gap);
            stack.spacing = Gap;
            stack.childAlignment = TextAnchor.UpperCenter;
            stack.childControlWidth = true;
            stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            var fit = go.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        internal static RectTransform Row(RectTransform panel, string name, float high)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(panel, false);
            var size = go.GetComponent<LayoutElement>();
            size.minHeight = high;
            size.preferredHeight = high;
            size.minWidth = MinWide;
            size.preferredWidth = MinWide;
            return (RectTransform)go.transform;
        }

        private static void Head(RectTransform panel, string text, ScoutingDialog box)
        {
            var row = Row(panel, "head", 26f);
            var title = OnlineWindow.Label(row, text, 16, FontStyle.Bold, WardrobeLook.Accent);
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;
            OnlineWindow.Place(title.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 0f), new Vector2(-30f, 0f));
            var close = OnlineWindow.MakeGameButton(row, "X", 24f, 24f, () => Shut(box));
            close.GetComponent<Image>().color = WardrobeLook.Danger;
            close.GetComponent<LayoutElement>().ignoreLayout = true;
            OnlineWindow.Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-24f, -12f), new Vector2(0f, 12f));
        }

        private static void Shut(ScoutingDialog box)
        {
            try
            {
                if (box != null && box.CloseButton != null) box.CloseButton.onClick.Invoke();
                else if (box != null) AccessTools.Method(box.GetType(), "Close")?.Invoke(box, null);
            }
            catch (Exception e) { Plugin.Caught("[scout] close: " + e.Message); }
        }

        private static void Alarm(RectTransform panel, List<string> names)
        {
            var row = Row(panel, "alarm", 44f);
            var back = row.gameObject.AddComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.color = FoeBack;
            back.raycastTarget = false;
            row.gameObject.AddComponent<ScoutGlow>().Low = 0.7f;
            var list = new StringBuilder();
            for (int i = 0; i < names.Count; i++) { if (i > 0) list.Append(", "); list.Append(names[i]); }
            var head = OnlineWindow.Label(row, names.Count == 1 ? Lang.T("В разведке игрок!") : Lang.T("В разведке игроки!"), 15, FontStyle.Bold, Color.white);
            head.alignment = TextAnchor.MiddleCenter;
            head.raycastTarget = false;
            OnlineWindow.Place(head.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(-8f, -2f));
            var who = OnlineWindow.Label(row, list.ToString(), 13, FontStyle.Bold, WardrobeLook.DangerText);
            who.alignment = TextAnchor.MiddleCenter;
            who.raycastTarget = false;
            who.horizontalOverflow = HorizontalWrapMode.Wrap;
            OnlineWindow.Place(who.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, 2f), new Vector2(-8f, 0f));
        }

        internal static void Caption(RectTransform panel, string text)
        {
            var row = Row(panel, "caption", 18f);
            var label = OnlineWindow.Label(row, text, 12, FontStyle.Bold, WardrobeLook.Label);
            label.alignment = TextAnchor.LowerLeft;
            label.raycastTarget = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), Vector2.zero);
        }

        internal static RectTransform Grid(RectTransform panel, string name, List<GameObject> parts, int most, float target, float wide = MinWide)
        {
            if (parts.Count == 0) return null;
            var first = parts[0].transform as RectTransform;
            var full = first != null ? first.rect.size : Vector2.zero;
            if (full.x < 1f || full.y < 1f) full = new Vector2(90f, 90f);
            float k = Mathf.Min(1f, target / Mathf.Max(full.x, full.y));
            var cell = full * k;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(GridLayoutGroup));
            go.transform.SetParent(panel, false);
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Card;
            var grid = go.GetComponent<GridLayoutGroup>();
            int cols = Mathf.Max(1, Mathf.Min(most, Mathf.FloorToInt((wide - 8f + Gap) / (cell.x + Gap))));
            grid.cellSize = cell;
            grid.spacing = new Vector2(Gap, Gap);
            grid.padding = new RectOffset(4, 4, 4, 4);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = cols;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            foreach (var part in parts)
            {
                if (part == null) continue;
                var seat = new GameObject("seat", typeof(RectTransform));
                seat.transform.SetParent(go.transform, false);
                var rt = part.transform as RectTransform;
                part.transform.SetParent(seat.transform, false);
                if (rt == null) continue;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = full;
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = new Vector3(k, k, 1f);
            }
            return (RectTransform)go.transform;
        }

        private static void Danger(RectTransform panel, ScoutingDialog box)
        {
            var text = Get<Text>(box, "ComplexityText");
            var tint = Get<Image>(box, "ComplexityBackgroundImage");
            if (text == null || string.IsNullOrEmpty(text.text)) return;
            var row = Row(panel, "danger", 22f);
            var back = row.gameObject.AddComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            var c = tint != null ? tint.color : WardrobeLook.Tab;
            back.color = new Color(Mathf.Min(1f, c.r * 1.6f), Mathf.Min(1f, c.g * 1.6f), Mathf.Min(1f, c.b * 1.6f), 1f);
            back.raycastTarget = false;
            var label = OnlineWindow.Label(row, text.text, 13, FontStyle.Bold, Color.white);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        private static void Reward(RectTransform panel, ScoutingDialog box)
        {
            var exp = Get<DialogPrice>(box, "exp");
            var cash = Get<DialogPrice>(box, "cash");
            if (exp == null && cash == null) return;
            var caption = Get<Text>(box, "RewardsCaptionText");
            var row = Row(panel, "reward", 28f);
            var back = row.gameObject.AddComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Card;
            back.raycastTarget = false;
            var line = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.padding = new RectOffset(8, 8, 2, 2);
            line.spacing = 6f;
            line.childAlignment = TextAnchor.MiddleCenter;
            line.childControlWidth = true;
            line.childControlHeight = true;
            line.childForceExpandWidth = false;
            line.childForceExpandHeight = false;
            if (caption != null && !string.IsNullOrEmpty(caption.text)) Bit(row, null, caption.text, WardrobeLook.Label, 12);
            if (exp != null && exp.gameObject.activeSelf) Bit(row, Icon(exp), "+" + exp.Text.text.TrimStart('+', ' '), WardrobeLook.Good, 14);
            if (cash != null && cash.gameObject.activeSelf) Bit(row, Icon(cash), cash.Text.text, WardrobeLook.Accent, 14);
        }

        private static Sprite Icon(DialogPrice price)
        {
            try { return (AccessTools.Property(typeof(DialogPrice), "IconImage")?.GetValue(price, null) as Image)?.sprite; }
            catch (Exception e) { Plugin.Caught("[scout] reward icon: " + e.Message); return null; }
        }

        private static void Bit(Transform row, Sprite icon, string text, Color color, int size)
        {
            if (icon != null)
            {
                var pic = new GameObject("icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                pic.transform.SetParent(row, false);
                var art = pic.GetComponent<Image>();
                art.sprite = icon;
                art.preserveAspect = true;
                art.raycastTarget = false;
                var le = pic.GetComponent<LayoutElement>();
                le.preferredWidth = le.minWidth = 18f;
                le.preferredHeight = le.minHeight = 18f;
            }
            var label = OnlineWindow.Label(row, text, size, FontStyle.Bold, color);
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.alignment = TextAnchor.MiddleLeft;
        }

        private static void Bottom(RectTransform panel, string text, Button attack, bool attacking)
        {
            var row = Row(panel, "bottom", 56f);
            var go = OnlineWindow.MakeGameButton(row, text, 260f, 42f, () =>
            {
                try { if (attack != null && attack.interactable) attack.onClick.Invoke(); }
                catch (Exception e) { Plugin.Caught("[scout] attack: " + e.Message); }
            });
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-130f, -21f), new Vector2(130f, 21f));
            var label = go.GetComponentInChildren<Text>();
            if (label != null) { label.resizeTextMaxSize = 20; label.fontSize = 20; }
            if (!attacking) return;
            go.GetComponent<Image>().color = WardrobeLook.Accent;
            if (label != null) label.color = WardrobeLook.OnAccent;
        }

        internal static void Hide(RectTransform root, RectTransform panel)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var kid = root.GetChild(i);
                if (kid != panel) kid.gameObject.SetActive(false);
            }
            var canvas = root.GetComponentInParent<Canvas>();
            var stage = canvas != null ? canvas.transform as RectTransform : null;
            bool whole = stage != null && root.rect.width >= stage.rect.width * 0.9f;
            if (whole) return;
            foreach (var art in root.GetComponents<Graphic>()) art.enabled = false;
        }

        private static void Mark(GameObject widget)
        {
            if (widget == null || widget.GetComponent<ScoutContour>() != null) return;
            var scout = widget.GetComponent<ScoutingWidget>();
            var face = AccessTools.Field(typeof(ScoutingWidget), "AvatarImage")?.GetValue(scout) as Image;
            var glow = widget.AddComponent<ScoutContour>();
            foreach (var art in widget.GetComponentsInChildren<Image>(true))
            {
                if (art == null || art == face || art.sprite == null || !art.enabled) continue;
                if (face != null && art.transform.IsChildOf(face.transform)) continue;
                glow.Lines.Add(Line(art, 3f));
                glow.Lines.Add(Line(art, 6f));
            }
            var name = AccessTools.Field(typeof(ScoutingWidget), "NameText")?.GetValue(scout) as Text;
            if (name != null)
            {
                name.color = Foe;
                name.fontStyle = FontStyle.Bold;
            }
        }

        private static Outline Line(Image art, float far)
        {
            var line = art.gameObject.AddComponent<Outline>();
            line.effectColor = Foe;
            line.effectDistance = new Vector2(far, -far);
            line.useGraphicAlpha = true;
            return line;
        }

        private static void Dump(RectTransform root)
        {
            var told = new StringBuilder();
            told.Append(root.name).Append(' ').Append(root.rect.size).Append(" scale ").Append(root.lossyScale.x.ToString("0.00")).Append(" | ");
            for (int i = 0; i < root.childCount; i++)
            {
                var kid = root.GetChild(i) as RectTransform;
                if (kid != null) told.Append(kid.name).Append(' ').Append(kid.rect.size).Append("; ");
            }
            Plugin.Trace("[scout] window parts: " + told);
        }
    }

    internal sealed class ScoutGlow : MonoBehaviour
    {
        internal float Low = 0.45f;
        private Graphic _art;
        private float _top = -1f;

        private void Awake() { _art = GetComponent<Graphic>(); }

        private void Update()
        {
            if (_art == null) return;
            var c = _art.color;
            if (_top < 0f) _top = c.a;
            c.a = _top * (Low + (1f - Low) * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)));
            _art.color = c;
        }
    }

    internal sealed class ScoutContour : MonoBehaviour
    {
        internal readonly List<Outline> Lines = new List<Outline>();

        private void Update()
        {
            float a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f));
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = Lines[i];
                if (line == null) continue;
                var c = line.effectColor;
                c.a = a * (i % 2 == 0 ? 1f : 0.6f);
                line.effectColor = c;
            }
        }
    }

    [HarmonyPatch(typeof(ScoutingDialog), "InitializeDialog")]
    internal static class ScoutViewPatch
    {
        private static void Postfix(ScoutingDialog __instance, ScoutingDialogParams dialogParams)
        {
            try { ScoutView.Born(__instance, dialogParams); }
            catch (Exception e) { Plugin.Caught("[scout] window shape: " + e.Message); }
        }
    }
}
