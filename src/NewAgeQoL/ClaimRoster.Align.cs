using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class ClaimRoster
    {
        private const float Pad = 6f;
        private const float Space = 10f;
        private const float IconGap = 3f;
        private const float IconPart = 0.62f;

        private static readonly FieldInfo LoginField = AccessTools.Field(typeof(UserRowWidget), "LoginText");
        private static readonly FieldInfo ClassField = AccessTools.Field(typeof(UserRowWidget), "ClassImage");
        private static readonly FieldInfo ClanField = AccessTools.Field(typeof(UserRowWidget), "ClanIconImage");
        private static readonly FieldInfo VipField = AccessTools.Field(typeof(UserRowWidget), "PremiumImage");
        private static readonly FieldInfo RightsField = AccessTools.Field(typeof(UserRowWidget), "RightsImage");
        private static readonly FieldInfo DealerField = AccessTools.Field(typeof(UserRowWidget), "DealerImage");
        private static readonly FieldInfo RankIconField = AccessTools.Field(typeof(UserRowWidget), "OptionalRankImage");

        private static T Part<T>(FieldInfo field, UserRowWidget widget) where T : class => field != null && widget != null ? field.GetValue(widget) as T : null;

        private static float High(RectTransform root) => root.sizeDelta.y > 4f ? root.sizeDelta.y : (root.rect.height > 4f ? root.rect.height : 34f);

        private static void Loosen(Slot slot)
        {
            var widget = slot.Widget;
            var root = (RectTransform)widget.transform;
            foreach (var group in root.GetComponentsInChildren<LayoutGroup>(true)) group.enabled = false;
            foreach (var fitter in root.GetComponentsInChildren<ContentSizeFitter>(true)) fitter.enabled = false;
            var rankIcon = Part<Image>(RankIconField, widget);
            if (rankIcon != null) rankIcon.gameObject.SetActive(false);
            if (widget.OptionalRankText != null) widget.OptionalRankText.gameObject.SetActive(false);

            var login = Part<Text>(LoginField, widget);
            var level = Part<Text>(LevelField, widget);
            if (level != null)
            {
                var copy = UnityEngine.Object.Instantiate(level.gameObject, root, false);
                copy.name = "QoLRank";
                foreach (var extra in copy.GetComponents<Component>())
                    if (!(extra is Transform) && !(extra is CanvasRenderer) && !(extra is Text)) UnityEngine.Object.Destroy(extra);
                for (int i = copy.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(copy.transform.GetChild(i).gameObject);
                slot.Rank = copy.GetComponent<Text>();
                slot.Rank.text = "";
            }
            Line(login);
            Line(level);
            Line(slot.Rank);
            foreach (var image in new[] { Part<Image>(ClassField, widget), Part<Image>(ClanField, widget), Part<Image>(VipField, widget), Part<Image>(RightsField, widget), Part<Image>(DealerField, widget) })
                if (image != null) image.preserveAspect = true;
        }

        private static void Line(Text text)
        {
            if (text == null) return;
            if (text.resizeTextForBestFit)
            {
                text.fontSize = Mathf.Clamp(text.fontSize, text.resizeTextMinSize, text.resizeTextMaxSize);
                text.resizeTextForBestFit = false;
            }
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.alignment = TextAnchor.MiddleLeft;
        }

        private static bool Visible(Graphic g) => g != null && g.gameObject.activeSelf && g.enabled;

        private static float Width(Text text) => Visible(text) && !string.IsNullOrEmpty(text.text) ? Mathf.Ceil(text.preferredWidth) : 0f;

        private static void Align()
        {
            float login = 0f, level = 0f, rank = 0f, high = 0f;
            int extras = 0;
            foreach (var slot in Slots.Values)
            {
                var widget = slot.Widget;
                if (widget == null || slot.Holder == null) continue;
                high = Mathf.Max(high, High((RectTransform)widget.transform));
                login = Mathf.Max(login, Width(Part<Text>(LoginField, widget)));
                level = Mathf.Max(level, Width(Part<Text>(LevelField, widget)));
                rank = Mathf.Max(rank, Width(slot.Rank));
                int n = 0;
                if (Visible(Part<Image>(VipField, widget))) n++;
                if (Visible(Part<Image>(RightsField, widget))) n++;
                if (Visible(Part<Image>(DealerField, widget))) n++;
                extras = Mathf.Max(extras, n);
            }
            if (high <= 0f) return;

            float icon = Mathf.Round(high * IconPart);
            float atLogin = Pad + icon + Space;
            float atLevel = atLogin + login + Space;
            float atRank = atLevel + level + Space;
            float atClan = atRank + (rank > 0f ? rank + Space : 0f);
            float wide = atClan + icon + extras * (icon + IconGap) + Pad;

            foreach (var slot in Slots.Values)
            {
                var widget = slot.Widget;
                if (widget == null || slot.Holder == null) continue;
                var root = (RectTransform)widget.transform;
                float h = High(root);
                Pin(root, Part<Image>(ClassField, widget), Pad, icon, icon);
                Pin(root, Part<Text>(LoginField, widget), atLogin, login, h);
                Pin(root, Part<Text>(LevelField, widget), atLevel, level, h);
                Pin(root, slot.Rank, atRank, rank, h);
                Pin(root, Part<Image>(ClanField, widget), atClan, icon, icon);
                float x = atClan + icon + IconGap;
                foreach (var image in new[] { Part<Image>(VipField, widget), Part<Image>(RightsField, widget), Part<Image>(DealerField, widget) })
                {
                    if (!Visible(image)) continue;
                    Pin(root, image, x, icon, icon);
                    x += icon + IconGap;
                }
                root.sizeDelta = new Vector2(wide, root.sizeDelta.y);
                var le = slot.Holder.GetComponent<LayoutElement>();
                if (le != null) le.preferredWidth = wide * Shrink;
            }

            var grid = _rows != null ? _rows.GetComponent<GridLayoutGroup>() : null;
            if (grid != null) grid.cellSize = new Vector2(wide * Shrink, grid.cellSize.y);
        }

        private static void Pin(RectTransform root, Graphic g, float x, float w, float h)
        {
            if (g == null) return;
            var rt = g.rectTransform;
            if (rt.parent != root) rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.sizeDelta = new Vector2(Mathf.Max(1f, w), h);
            rt.anchoredPosition = new Vector2(x, 0f);
        }
    }
}
