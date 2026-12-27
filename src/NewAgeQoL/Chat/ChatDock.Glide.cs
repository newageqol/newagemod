using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class ChatDock
    {
        private const float PaperThin = 0.62f;
        private const float BoxThin = 0.5f;

        private static readonly BarGlide[] Glides = { new BarGlide(), new BarGlide(), new BarGlide(), new BarGlide(), new BarGlide() };
        private static object _glideOf;

        internal static readonly FightRest Rest = new FightRest();

        private static RectTransform Strip(Transform host, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(2f, 2f);
            rt.offsetMax = new Vector2(-2f, -2f);
            var paint = go.GetComponent<Image>();
            paint.color = color;
            paint.sprite = Ui.Rounded(8);
            paint.type = Image.Type.Sliced;
            paint.raycastTarget = false;
            return rt;
        }

        private static bool Another(object source)
        {
            if (ReferenceEquals(source, _glideOf)) return false;
            _glideOf = source;
            return true;
        }

        private static void Own(int row, long now, long top, bool jump)
        {
            Rest.Keep(row, now, top);
            Value(row, now, top, jump);
        }

        private static void Glide()
        {
            float passed = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            for (int row = 0; row < Glides.Length; row++)
            {
                if (Fills[row] == null || !Glides[row].Step(passed)) continue;
                Reach(Fills[row], Glides[row].Front);
            }
        }

        private static void Reach(RectTransform strip, float part)
        {
            bool drawn = part > 0.002f;
            if (strip.gameObject.activeSelf != drawn) strip.gameObject.SetActive(drawn);
            if (drawn && strip.anchorMax.x != part) strip.anchorMax = new Vector2(part, 1f);
        }
    }
}
