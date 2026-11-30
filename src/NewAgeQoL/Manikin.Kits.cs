using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Manikin
    {
        private static GameObject _tabsGo;
        private static Text _wipeText;
        private static int _edit;

        private static string[] Raw()
        {
            string raw = Plugin.CfgManikin != null ? Plugin.CfgManikin.Value ?? "" : "";
            return raw.Split('|');
        }

        internal static int KitCount => Raw().Length;

        internal static int Active
        {
            get
            {
                int at = Plugin.CfgManikinKit != null ? Plugin.CfgManikinKit.Value : 0;
                return Mathf.Clamp(at, 0, KitCount - 1);
            }
            set
            {
                if (Plugin.CfgManikinKit != null) Plugin.CfgManikinKit.Value = Mathf.Clamp(value, 0, KitCount - 1);
            }
        }

        internal static Dictionary<int, int> Saved() => Saved(Active);

        internal static Dictionary<int, int> Saved(int index)
        {
            var map = new Dictionary<int, int>();
            var kits = Raw();
            if (index < 0 || index >= kits.Length) return map;
            foreach (var part in kits[index].Split(','))
            {
                var pair = part.Split(':');
                if (pair.Length != 2) continue;
                int slot, thing;
                if (!int.TryParse(pair[0].Trim(), out slot) || !int.TryParse(pair[1].Trim(), out thing)) continue;
                if (slot <= 0 || thing <= 0) continue;
                map[slot] = thing;
            }
            Pack(map);
            return map;
        }

        internal static List<int> Filled()
        {
            var list = new List<int>();
            int count = KitCount;
            for (int i = 0; i < count; i++)
                if (Saved(i).Count > 0) list.Add(i);
            return list;
        }

        private static string Line(Dictionary<int, int> map)
        {
            var text = new System.Text.StringBuilder();
            foreach (var pair in map)
            {
                if (pair.Value <= 0) continue;
                if (text.Length > 0) text.Append(',');
                text.Append(pair.Key).Append(':').Append(pair.Value);
            }
            return text.ToString();
        }

        private static void Store(int index, string line)
        {
            if (Plugin.CfgManikin == null || index < 0) return;
            var kits = new List<string>(Raw());
            while (kits.Count <= index) kits.Add("");
            kits[index] = line ?? "";
            Plugin.CfgManikin.Value = string.Join("|", kits.ToArray());
        }

        private static void Show(int index)
        {
            ManikinPicker.Close();
            _edit = Mathf.Clamp(index, 0, KitCount - 1);
            Wear.Clear();
            foreach (var pair in Saved(_edit)) Wear[pair.Key] = pair.Value;
            _shownSeen = -1;
            Paint();
            Tabs();
            Plugin.Trace("[kit] showing spare kit " + (_edit + 1) + " of " + KitCount + ", items " + Wear.Count);
        }

        private static void Add()
        {
            int count = KitCount;
            if (count >= MaxKits) return;
            Store(count, "");
            Show(count);
        }

        private static void Remove()
        {
            if (Plugin.CfgManikin == null) return;
            var kits = new List<string>(Raw());
            if (kits.Count <= 1) return;
            int at = Mathf.Clamp(_edit, 0, kits.Count - 1);
            int chosen = Active;
            kits.RemoveAt(at);
            Plugin.CfgManikin.Value = string.Join("|", kits.ToArray());
            Active = chosen > at ? chosen - 1 : chosen;
            Plugin.Trace("[kit] spare kit " + (at + 1) + " removed, left " + kits.Count);
            Show(Mathf.Max(0, at - 1));
        }

        private static void Tabs()
        {
            if (_panelGo == null) return;
            if (_tabsGo != null) Object.Destroy(_tabsGo);

            _tabsGo = new GameObject("kits", typeof(RectTransform));
            _tabsGo.transform.SetParent(_panelGo.transform, false);
            var row = (RectTransform)_tabsGo.transform;
            OnlineWindow.Place(row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(22f, -112f), new Vector2(-22f, -82f));

            var head = OnlineWindow.Label(_tabsGo.transform, Lang.T("Набор:"), 13, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place(head.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(70f, 0f));
            head.alignment = TextAnchor.MiddleLeft;
            head.raycastTarget = false;

            int count = KitCount;
            int active = _edit;
            float x = 70f;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                bool empty = Saved(i).Count == 0;
                Tab(row, (i + 1).ToString(), x, i == active, empty, () => Show(index));
                x += 42f;
            }
            if (count < MaxKits) Tab(row, "+", x, false, true, Add);
        }

        private static void Tab(RectTransform row, string text, float x, bool on, bool empty, System.Action click)
        {
            var go = new GameObject("kit", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(row, false);
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(x, 0f), new Vector2(x + 36f, 0f));
            var image = go.GetComponent<Image>();
            image.sprite = OnlineWindow.Rounded(8);
            image.type = Image.Type.Sliced;
            image.color = on ? WardrobeLook.Accent : WardrobeLook.Tab;

            var label = OnlineWindow.Label(go.transform, text, 15, FontStyle.Bold,
                on ? WardrobeLook.OnAccent : empty ? WardrobeLook.Faint : WardrobeLook.Bright);
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            label.raycastTarget = false;

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() => click());
        }
    }
}
