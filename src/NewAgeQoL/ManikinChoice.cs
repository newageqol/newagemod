using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class ManikinChoice
    {
        private const float PanelW = 470f;
        private const float Pad = 18f;
        private const float Icon = 40f;
        private const float IconGap = 4f;
        private const int PerRow = 9;
        private const float CardHead = 30f;
        private const float CardGap = 10f;

        private static readonly int[] Order =
        {
            1, 2, 3, 4, 5, 6, 13, 14, 25, 26, 7, 8, 9, 10, 12, 11, 20, 19, 15, 16, 17, 18, 21, 22, 23, 24
        };

        private static readonly List<KeyValuePair<Image, int>> Waiting = new List<KeyValuePair<Image, int>>();

        private static GameObject _canvasGo;
        private static float _lookAt;

        private sealed class Entry
        {
            internal string Name;
            internal List<int> Things;
            internal bool Gold;
            internal bool Worn;
            internal System.Action Click;
        }

        internal static bool Offer()
        {
            if (Artifacts.Busy || SideButtons.InCombat() || SideButtons.ClaimLocked()) return false;
            var filled = Manikin.Filled();
            bool back = Artifacts.HasStash;
            if (filled.Count <= 1)
            {
                if (!back && filled.Count == 1 && Manikin.Active != filled[0]) Manikin.Active = filled[0];
                return false;
            }
            try
            {
                Manikin.Close();
                Open(back ? Changes(filled) : Choices(filled), back);
                return true;
            }
            catch (System.Exception e)
            {
                Plugin.Fault("[kit] kit choice window: " + e);
                Close();
                return false;
            }
        }

        private static List<Entry> Choices(List<int> filled)
        {
            var list = new List<Entry>();
            int active = Manikin.Active;
            foreach (int index in filled)
            {
                int kit = index;
                list.Add(new Entry
                {
                    Name = Lang.F("Набор {0}", kit + 1),
                    Things = Things(Manikin.Saved(kit)),
                    Gold = kit == active,
                    Click = () => Stash(kit),
                });
            }
            return list;
        }

        private static List<Entry> Changes(List<int> filled)
        {
            var list = new List<Entry>
            {
                new Entry
                {
                    Name = Lang.T("Основной набор"),
                    Things = Things(Artifacts.MainSet()),
                    Gold = true,
                    Click = Restore,
                },
            };
            int worn = Artifacts.KitOn ? Manikin.Active : -1;
            foreach (int index in filled)
            {
                int kit = index;
                list.Add(new Entry
                {
                    Name = Lang.F("Набор {0}", kit + 1),
                    Things = Things(Manikin.Saved(kit)),
                    Worn = kit == worn,
                    Click = () => Change(kit),
                });
            }
            return list;
        }

        internal static void Close()
        {
            if (_canvasGo != null) Object.Destroy(_canvasGo);
            _canvasGo = null;
            Waiting.Clear();
        }

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            Close();
            return true;
        }

        internal static void Tick()
        {
            if (_canvasGo == null || Waiting.Count == 0 || Time.unscaledTime < _lookAt) return;
            _lookAt = Time.unscaledTime + 0.4f;
            for (int i = Waiting.Count - 1; i >= 0; i--)
            {
                var pair = Waiting[i];
                if (pair.Key == null) { Waiting.RemoveAt(i); continue; }
                var exact = Flasks.Exact(pair.Value);
                if (exact == null) continue;
                pair.Key.sprite = exact;
                pair.Key.color = Color.white;
                Waiting.RemoveAt(i);
            }
        }

        private static void Stash(int kit)
        {
            Close();
            if (Artifacts.Busy || Artifacts.HasStash) return;
            Manikin.Active = kit;
            Plugin.Trace("[kit] spare kit " + (kit + 1) + " chosen for the storage trip");
            Artifacts.Stash();
        }

        private static void Restore()
        {
            Close();
            if (Artifacts.Busy || !Artifacts.HasStash) return;
            Plugin.Trace("[kit] main set chosen, returning it");
            Artifacts.Restore();
        }

        private static void Change(int kit)
        {
            Close();
            if (Artifacts.Busy || !Artifacts.HasStash) return;
            Plugin.Trace("[kit] spare kit " + (kit + 1) + " chosen instead of the worn one");
            Artifacts.Switch(kit);
        }

        private static List<int> Things(Dictionary<int, int> kit)
        {
            var list = new List<int>();
            var seen = new HashSet<int>();
            foreach (int slot in Order)
                if (kit.TryGetValue(slot, out int thing) && thing > 0) { list.Add(thing); seen.Add(slot); }
            foreach (var pair in kit)
                if (pair.Value > 0 && !seen.Contains(pair.Key)) list.Add(pair.Value);
            return list;
        }

        private static float CardHeight(int items)
        {
            int rows = Mathf.Max(1, (items + PerRow - 1) / PerRow);
            return CardHead + rows * Icon + (rows - 1) * IconGap + 12f;
        }

        private static void Open(List<Entry> entries, bool back)
        {
            Close();
            var go = new GameObject("QoLKitChoice", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo = go;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 815;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            UiScale.Own(scaler);

            var backGo = new GameObject("backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)backGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            backGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
            backGo.GetComponent<Button>().onClick.AddListener(Close);

            float cards = 0f;
            foreach (var entry in entries) cards += CardHeight(entry.Things.Count);
            cards += (entries.Count - 1) * CardGap;

            float top = 70f;
            float foot = 38f;
            float high = top + cards + foot;

            var panelGo = new GameObject("panel", typeof(RectTransform), typeof(Image), typeof(Outline));
            panelGo.transform.SetParent(go.transform, false);
            var prt = (RectTransform)panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, high);
            prt.anchoredPosition = Vector2.zero;
            float fit = Mathf.Min(1f, 1020f / high);
            prt.localScale = new Vector3(fit, fit, 1f);
            var plate = panelGo.GetComponent<Image>();
            plate.color = WardrobeLook.Window;
            plate.sprite = OnlineWindow.Rounded(16);
            plate.type = Image.Type.Sliced;
            var outline = panelGo.GetComponent<Outline>();
            outline.effectColor = WardrobeLook.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var title = OnlineWindow.Label(panelGo.transform, back ? Lang.T("Во что переодеться?") : Lang.T("Какой запасной набор надеть?"),
                20, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(Pad, -48f), new Vector2(-64f, -14f));
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;
            OnlineWindow.MakeCloseButton(panelGo.transform, Close);

            float y = -top;
            foreach (var entry in entries)
            {
                float h = CardHeight(entry.Things.Count);
                Card(panelGo.transform, entry, y, h);
                y -= h + CardGap;
            }

            var hint = OnlineWindow.Label(panelGo.transform,
                back ? Lang.T("Левая кнопка мыши — переодеться в этот набор") : Lang.T("Левая кнопка мыши — надеть запасной набор"),
                12, FontStyle.Normal, WardrobeLook.Faint);
            OnlineWindow.Place(hint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(Pad, 8f), new Vector2(-Pad, foot - 4f));
            hint.raycastTarget = false;

            Plugin.Trace("[kit] kit choice opened: " + entries.Count + " cards" + (back ? ", spare kit is on" : ""));
        }

        private static void Card(Transform host, Entry entry, float y, float h)
        {
            var things = entry.Things;
            bool gold = entry.Gold || entry.Worn;
            var go = new GameObject("kit", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(host, false);
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(Pad, y - h), new Vector2(-Pad, y));
            var image = go.GetComponent<Image>();
            image.sprite = OnlineWindow.Rounded(10);
            image.type = Image.Type.Sliced;
            image.color = WardrobeLook.Card;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = gold ? WardrobeLook.Accent : WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);

            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.45f, 1.45f, 1.45f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            button.colors = colors;
            if (entry.Worn) button.interactable = false;
            else
            {
                var click = entry.Click;
                button.onClick.AddListener(() => click());
            }

            var name = OnlineWindow.Label(go.transform, entry.Name, 15, FontStyle.Bold,
                gold ? WardrobeLook.Accent : WardrobeLook.Bright);
            OnlineWindow.Place(name.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(12f, -CardHead), new Vector2(-12f, -4f));
            name.alignment = TextAnchor.MiddleLeft;
            name.raycastTarget = false;

            string note = entry.Worn ? Lang.F("надет · вещей: {0}", things.Count) : Lang.F("вещей: {0}", things.Count);
            var count = OnlineWindow.Label(go.transform, note, 12, FontStyle.Normal, entry.Worn ? WardrobeLook.Accent : WardrobeLook.Label);
            OnlineWindow.Place(count.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(12f, -CardHead), new Vector2(-12f, -4f));
            count.alignment = TextAnchor.MiddleRight;
            count.raycastTarget = false;

            float wide = PerRow * Icon + (PerRow - 1) * IconGap;
            for (int i = 0; i < things.Count; i++)
            {
                int col = i % PerRow, row = i / PerRow;
                var cellGo = new GameObject("item", typeof(RectTransform), typeof(Image));
                cellGo.transform.SetParent(go.transform, false);
                var crt = (RectTransform)cellGo.transform;
                crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 1f);
                crt.pivot = new Vector2(0f, 1f);
                crt.sizeDelta = new Vector2(Icon, Icon);
                crt.anchoredPosition = new Vector2(-wide * 0.5f + col * (Icon + IconGap), -CardHead - row * (Icon + IconGap));
                var cell = cellGo.GetComponent<Image>();
                cell.sprite = OnlineWindow.Rounded(6);
                cell.type = Image.Type.Sliced;
                cell.color = WardrobeLook.Field;
                cell.raycastTarget = false;

                var picGo = new GameObject("pic", typeof(RectTransform), typeof(Image));
                picGo.transform.SetParent(cellGo.transform, false);
                OnlineWindow.Place((RectTransform)picGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(2f, 2f), new Vector2(-2f, -2f));
                var pic = picGo.GetComponent<Image>();
                pic.preserveAspect = true;
                pic.raycastTarget = false;
                var exact = Flasks.Exact(things[i]);
                if (exact != null) pic.sprite = exact;
                else
                {
                    pic.sprite = Flasks.IconFor(things[i]);
                    pic.color = new Color(1f, 1f, 1f, 0.5f);
                    Waiting.Add(new KeyValuePair<Image, int>(pic, things[i]));
                }
            }
        }
    }
}
