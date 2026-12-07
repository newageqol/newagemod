using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using HarmonyLib;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Wardrobe
    {
        private static void Show(WardrobePicture picture)
        {
            if (_doll == null || _dollBox == null) return;
            if (picture.Rgba == null || picture.Width <= 0 || picture.Height <= 0)
            {
                _doll.enabled = false;
                _dollNote.text = Lang.F("Кукла не нарисовалась: {0}", picture.Error ?? Lang.T("нет картинки"));
                Plugin.Warn("[wardrobe] doll: " + (picture.Error ?? "no picture"));
                return;
            }
            try
            {
                var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.RGBA32, false);
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                texture.LoadRawTextureData(picture.Rgba);
                texture.Apply(false, true);
                if (_texture != null) UnityEngine.Object.Destroy(_texture);
                _texture = texture;
                _doll.texture = texture;
                _doll.enabled = true;
                _dollNote.text = picture.Error != null ? picture.Error : "";

                float boxH = _dollBox.rect.height > 1f ? _dollBox.rect.height : 400f;
                float body = picture.BodyHeight > 1f ? picture.BodyHeight : picture.Height * 0.7f;
                float k = boxH * 0.8f / body;
                var rt = _doll.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(picture.PivotX, picture.PivotY);
                rt.sizeDelta = new Vector2(picture.Width * k, picture.Height * k);
                rt.anchoredPosition = new Vector2(0f, boxH * 0.06f);
            }
            catch (Exception e)
            {
                _doll.enabled = false;
                _dollNote.text = Lang.F("Кукла не нарисовалась: {0}", e.Message);
                Plugin.Warn("[wardrobe] doll in window: " + e.Message);
            }
        }

        private static void Race(int step)
        {
            var order = WardrobeData.RaceOrder;
            int at = Array.IndexOf(order, S.RaceId);
            at = ((at < 0 ? 0 : at) + step + order.Length) % order.Length;
            S.RaceId = order[at];
            S.Forget();
            S.Undress();
            S.Minimum();
            Changed(true);
        }

        private static void Klass(int step)
        {
            var race = S.Race;
            if (race == null || race.Classes.Count == 0) return;
            int at = race.Classes.IndexOf(S.ClassId);
            at = ((at < 0 ? 0 : at) + step + race.Classes.Count) % race.Classes.Count;
            S.ClassId = race.Classes[at];
            Changed(false);
        }

        private static void Turn(Action<int> action, int step) => action(step);

        private static void StepSub(int step)
        {
            int top = S.TopSub;
            if (top <= 0) { S.SubN = 0; return; }
            S.SubN = (S.SubN + step + top + 1) % (top + 1);
            S.Settle(true);
        }

        private static void StepRank(int step)
        {
            int count = WardrobeData.Ranks.Count;
            if (count == 0) return;
            for (int tries = 0; tries < count; tries++)
            {
                int next = (S.Rank + step * (tries + 1) + count * 4) % count;
                if (S.CanRank(next)) { S.Rank = next; return; }
            }
            Notice.Show(S.ClassId == WardrobeData.Ranger ? Lang.T("Рейнджеру крепость недоступна") : Lang.T("Для крепости не хватает сложения или уровня"), 4f);
        }

        private static void Raise(int i)
        {
            if (S.Free <= 0) { Notice.Show(Lang.T("Свободных очков нет"), 3f); return; }
            S.Dist[i]++;
            Changed(true);
        }

        private static void SetBase(int i, int want)
        {
            int now = S.Base(i);
            if (want == now) { Refresh(); return; }
            if (want > now)
            {
                int room = S.Free;
                if (room <= 0) { Notice.Show(Lang.T("Свободных очков нет"), 3f); Refresh(); return; }
                int add = Math.Min(want - now, room);
                if (add < want - now) Notice.Show(Lang.F("Свободных очков хватило до {0}", now + add), 4f);
                S.Dist[i] += add;
                Changed(true);
                return;
            }
            int target = Math.Max(want, S.Floor(i));
            string why = null;
            if (target > want)
            {
                var sub = S.Sub;
                why = sub != null && S.Need(i) >= target ? Lang.F("требования «{0}»", Lang.Game(sub.Name))
                    : S.SkillNeed(i) >= target ? Lang.F("умение «{0}»", Lang.Game(S.SkillNeedName(i)))
                    : S.Potion(i) > 0 ? Lang.T("база расы и эликсиры") : Lang.T("база расы");
            }
            string blocker = S.Blocker(i, target);
            if (blocker != null)
            {
                why = blocker;
                while (target < now && S.Blocker(i, target) != null) target++;
            }
            if (why != null) Notice.Show(Lang.F("Ниже {0} не опустить: {1}", target, why), 4f);
            if (target >= now) { Refresh(); return; }
            S.Dist[i] -= now - target;
            Changed(true);
        }

        private static void Lower(int i)
        {
            int now = S.Base(i);
            int step = now > S.Floor(i) ? 1 : 0;
            if (step <= 0)
            {
                var sub = S.Sub;
                Notice.Show(sub != null && S.Need(i) >= now
                    ? Lang.F("Ниже требований «{0}» не опустить: {1} {2}", Lang.Game(sub.Name), Lang.T(WardrobeData.StatNames[i]).ToLowerInvariant(), S.Need(i))
                    : S.SkillNeed(i) >= now
                    ? Lang.F("Ниже требований умения «{0}» не опустить: {1} {2}", Lang.Game(S.SkillNeedName(i)), Lang.T(WardrobeData.StatNames[i]).ToLowerInvariant(), S.SkillNeed(i))
                    : S.Potion(i) > 0 ? Lang.T("Ниже базы расы и выпитых эликсиров не опустить") : Lang.T("Ниже базы расы не опустить"), 4f);
                return;
            }
            string blocker = S.Blocker(i, now - step);
            if (blocker != null) { Notice.Show(Lang.F("Не опустить: {0}", blocker), 4f); return; }
            S.Dist[i] -= step;
            Changed(true);
        }

        private static void Ask(string text, Action yes) => Ask(text, yes, Lang.T("Распределить"));

        private static void Ask(string text, Action yes, string yesText, bool red = false) => Dialog(text, yesText, null, value => yes(), red);

        private static void Dialog(string text, string yesText, string placeholder, Action<string> ok, bool red = false)
        {
            CloseAsk();
            if (_panelGo == null) return;
            _askGo = new GameObject("ask", typeof(RectTransform), typeof(Image));
            _askGo.transform.SetParent(_panelGo.transform, false);
            var rt = (RectTransform)_askGo.transform;
            OnlineWindow.Place(rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _askGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

            bool typed = placeholder != null;
            var boxGo = new GameObject("box", typeof(RectTransform), typeof(Image), typeof(Outline));
            boxGo.transform.SetParent(_askGo.transform, false);
            var box = (RectTransform)boxGo.transform;
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(560f, typed ? 250f : 210f);
            var img = boxGo.GetComponent<Image>();
            img.color = WardrobeLook.Popup;
            img.sprite = OnlineWindow.Rounded(16);
            img.type = Image.Type.Sliced;
            var ol = boxGo.GetComponent<Outline>();
            ol.effectColor = WardrobeLook.Edge;
            ol.effectDistance = new Vector2(1f, -1f);

            var label = OnlineWindow.Label(box, text, 17, FontStyle.Normal, WardrobeLook.Bright);
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(24f, typed ? 118f : 70f), new Vector2(-24f, -20f));
            label.horizontalOverflow = HorizontalWrapMode.Wrap;

            InputField input = null;
            if (typed)
            {
                input = OnlineWindow.MakeInput(box, 400f, placeholder);
                var irt = (RectTransform)input.transform;
                irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0f);
                irt.pivot = new Vector2(0.5f, 0f);
                irt.sizeDelta = new Vector2(400f, 36f);
                irt.anchoredPosition = new Vector2(0f, 74f);
                input.characterLimit = 40;
                WardrobeLook.Style(input);
                input.ActivateInputField();
            }

            Action confirm = () =>
            {
                string value = input != null ? (input.text ?? "").Trim() : "";
                if (input != null && value.Length == 0) return;
                CloseAsk();
                ok?.Invoke(value);
            };
            var yrt = red ? GameButton(box, yesText, confirm, true) : (RectTransform)OnlineWindow.MakeGameButton(box, yesText, 200f, 44f, confirm).transform;
            yrt.anchorMin = yrt.anchorMax = new Vector2(0.5f, 0f);
            yrt.pivot = new Vector2(0.5f, 0f);
            yrt.sizeDelta = new Vector2(200f, 44f);
            yrt.anchoredPosition = new Vector2(-110f, 18f);
            var noBtn = OnlineWindow.MakeGameButton(box, Lang.T("Отмена"), 200f, 44f, CloseAsk);
            var nrt = (RectTransform)noBtn.transform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0f);
            nrt.pivot = new Vector2(0.5f, 0f);
            nrt.sizeDelta = new Vector2(200f, 44f);
            nrt.anchoredPosition = new Vector2(110f, 18f);
        }

        private static void CloseAsk()
        {
            if (_askGo != null) UnityEngine.Object.Destroy(_askGo);
            _askGo = null;
        }

        internal static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color, int radius)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            At(rt, x, y, w, h);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.sprite = OnlineWindow.Rounded(radius);
            img.type = Image.Type.Sliced;
            return rt;
        }

        internal static void At(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            if (rt != null) At(rt, x, y, w, h);
        }

        private static void Header(RectTransform parent, string text, float y)
        {
            var label = OnlineWindow.Label(parent, text, 16, FontStyle.Bold, WardrobeLook.Accent);
            At(label.rectTransform, 14f, y, 260f, 30f);
            label.alignment = TextAnchor.MiddleLeft;
        }

        private static Text Line(RectTransform parent, string name, float y)
        {
            var label = OnlineWindow.Label(parent, name, 15, FontStyle.Normal, WardrobeLook.Label);
            At(label.rectTransform, 18f, y, 170f, 26f);
            label.alignment = TextAnchor.MiddleLeft;
            var value = OnlineWindow.Label(parent, "", 16, FontStyle.Bold, WardrobeLook.Bright);
            At(value.rectTransform, ResultW - 132f, y, 116f, 26f);
            value.alignment = TextAnchor.MiddleRight;
            return value;
        }

        private static Text Opener(RectTransform parent, string name, float y, Action click)
        {
            var label = OnlineWindow.Label(parent, name, 15, FontStyle.Normal, WardrobeLook.Label);
            At(label.rectTransform, 16f, y, 110f, 34f);
            label.alignment = TextAnchor.MiddleLeft;
            var button = GameButton(parent, "", click, false);
            At(button, 126f, y + 2f, SideW - 12f - 126f, 30f);
            return button.GetComponentInChildren<Text>();
        }

        private static Text Cycler(RectTransform parent, string name, float y, Action<int> step)
        {
            var label = OnlineWindow.Label(parent, name, 15, FontStyle.Normal, WardrobeLook.Label);
            At(label.rectTransform, 16f, y, 110f, 34f);
            label.alignment = TextAnchor.MiddleLeft;
            float x = 126f;
            float right = SideW - 12f;
            var back = Arrow(parent, "‹", () => step(-1));
            At((RectTransform)back.transform, x, y + 2f, 34f, 30f);
            var next = Arrow(parent, "›", () => step(1));
            At((RectTransform)next.transform, right - 34f, y + 2f, 34f, 30f);
            var field = Box(parent, name + "Value", x + 38f, y + 2f, right - 34f - 4f - (x + 38f), 30f, WardrobeLook.Field, 8);
            var value = OnlineWindow.Label(field, "", 15, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(value.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 0f), new Vector2(-4f, 0f));
            value.resizeTextForBestFit = true;
            value.resizeTextMinSize = 10;
            value.resizeTextMaxSize = 15;
            return value;
        }

        internal static RectTransform GameButton(Transform host, string text, Action click, bool red)
        {
            var go = new GameObject(red ? "red" : "button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(host, false);
            var image = go.GetComponent<Image>();
            image.sprite = OnlineWindow.Rounded(8);
            image.type = Image.Type.Sliced;
            image.color = red ? WardrobeLook.Danger : WardrobeLook.Button;
            var label = OnlineWindow.Label(go.transform, text, 15, FontStyle.Bold, red ? WardrobeLook.DangerText : WardrobeLook.Bright);
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 4f), new Vector2(-10f, -4f));
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.resizeTextMaxSize = 15;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                try { click(); }
                catch (Exception e) { Plugin.Warn("[wardrobe] button: " + e.Message); }
            });
            return (RectTransform)go.transform;
        }

        internal static Button Arrow(Transform parent, string text, Action click)
        {
            var go = new GameObject("arrow", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = OnlineWindow.Rounded(8);
            img.type = Image.Type.Sliced;
            img.color = WardrobeLook.Button;
            var button = go.GetComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                try { click(); }
                catch (Exception e) { Plugin.Warn("[wardrobe] button: " + e.Message); }
            });
            var label = OnlineWindow.Label(go.transform, text, 18, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return button;
        }
    }
}
