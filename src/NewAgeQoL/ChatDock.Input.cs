using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.Chat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class ChatDock
    {
        internal static void Recipient(UserContextMenuData data)
        {
            if (data == null) return;
            Recipient(data.Id, data.Login);
        }

        internal static void WriteTo(int userId, string login)
        {
            try
            {
                if (Active) { Recipient(userId, login); return; }
                var cw = Controllers.Get<ChatWindowController>();
                if (cw == null) return;
                if (!cw.IsWindowOpened) cw.Open(null);
                try { cw.ActiveTab = EChatTab.PRIVATE; }
                catch (Exception e) { Plugin.Caught("[dock] private tab: " + e.Message); }
                cw.SetMessageRecipient(new UserContextMenuData(userId, login));
            }
            catch (Exception e) { Plugin.Warn("[dock] write to player: " + e.Message); }
        }

        internal static void Recipient(int id, string login)
        {
            _to = id;
            _toName = login ?? "";
            if (_tab != 0) Show(0);
            Chip();
            Focus();
        }

        internal static void Focus()
        {
            if (_input == null) return;
            _input.ActivateInputField();
            _snap = 3;
            End();
        }

        internal static void Type(string text)
        {
            if (_input == null || string.IsNullOrEmpty(text)) return;
            _input.text = (_input.text ?? "") + text;
            Focus();
        }

        internal static bool Ours(InputField field)
        {
            return _input != null && ReferenceEquals(_input, field);
        }

        private static void End()
        {
            if (_input == null) return;
            int last = _input.text != null ? _input.text.Length : 0;
            if (_input.selectionAnchorPosition == last && _input.selectionFocusPosition == last) return;
            _input.caretPosition = last;
            _input.selectionAnchorPosition = last;
            _input.selectionFocusPosition = last;
        }

        internal static void TeamAim()
        {
            if (_input == null) return;
            if (Clean().Length == 0) { Focus(); return; }
            Send(EChatMessageType.MSG_TEAM);
        }

        private static void Chip()
        {
            bool set = _to > 0;
            if (_chipPicked) Pick(false);
            if (_chip != null && _chip.activeSelf != set) _chip.SetActive(set);
            if (_chipText == null) { Inset(0f); return; }
            _chipText.text = set ? _toName + " :" : "";
            float wide = set ? _chipText.preferredWidth + 8f : 0f;
            var rt = (RectTransform)_chip.transform;
            rt.sizeDelta = new Vector2(wide, rt.sizeDelta.y);
            Inset(wide);
        }

        private static void Show(int tab)
        {
            _tab = tab;
            if (tab == 0) _unread = false;
            SeekShow(tab == 1);
            var holder = tab == 1 ? Board() : Talk;
            if (_view != null)
            {
                holder.CurrentScrollPosition = 0f;
                var scroll = ChatStay.Of(_view);
                if (scroll != null) scroll.verticalNormalizedPosition = 0f;
                ChatStay.Settle();
                _view.SetChatContent(holder);
                ChatStay.Settle();
                _bottomAt = Time.unscaledTime + 0.4f;
            }
            for (int i = 0; i < SheetLabels.Length; i++)
            {
                if (SheetLabels[i] == null) continue;
                SheetLabels[i].color = i == tab ? WardrobeLook.OnAccent : WardrobeLook.Label;
                var back = Sheets[i] != null ? Sheets[i].GetComponent<Image>() : null;
                if (back != null) back.color = i == tab ? WardrobeLook.Accent : WardrobeLook.Tab;
            }
            TabMark();
        }

        private static void Outside()
        {
            if (!Input.GetMouseButtonDown(0) || Time.unscaledTime - _menuAtTime < 0.3f) return;
            var menus = UnityEngine.Object.FindObjectsOfType<ContextMenu>();
            if (menus.Length == 0) return;
            foreach (var menu in menus)
            {
                var mrt = menu != null ? menu.transform as RectTransform : null;
                if (mrt == null) continue;
                var canvas = mrt.GetComponentInParent<Canvas>();
                var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(mrt, Input.mousePosition, cam)) return;
            }
            CloseMenus();
        }

        internal static void CloseMenus()
        {
            try
            {
                foreach (var menu in UnityEngine.Object.FindObjectsOfType<ContextMenu>())
                {
                    if (menu == null) continue;
                    menu.gameObject.SetActive(false);
                    menu.Close();
                }
                var slot = AccessTools.Field(typeof(ContextMenu), "_currentInstance");
                if (slot != null) slot.SetValue(null, null);
            }
            catch (Exception e) { Plugin.Caught("[dock] close menu: " + e.Message); }
        }

        private static void Probe()
        {
            if (Plugin.CfgVerbose == null || !Plugin.CfgVerbose.Value) return;
            if (Input.GetMouseButtonDown(0))
            {
                var irt = (RectTransform)_input.transform;
                if (!RectTransformUtility.RectangleContainsScreenPoint(irt, Input.mousePosition, null)) return;
                _probeAt = Time.unscaledTime;
                var system = EventSystem.current;
                if (system == null) { Plugin.Trace("[dock] field click: no EventSystem"); return; }
                var pointer = new PointerEventData(system) { position = Input.mousePosition };
                var hits = new List<RaycastResult>();
                system.RaycastAll(pointer, hits);
                var told = new StringBuilder();
                for (int i = 0; i < hits.Count && i < 4; i++)
                {
                    var go = hits[i].gameObject;
                    var canvas = go != null ? go.GetComponentInParent<Canvas>() : null;
                    told.Append(go != null ? go.name : "?").Append('@').Append(canvas != null ? canvas.rootCanvas.name + ":" + canvas.sortingOrder : "-").Append(' ');
                }
                Plugin.Trace("[dock] field click, under cursor: " + told);
                return;
            }
            if (_probeAt > 0f && Time.unscaledTime - _probeAt > 0.2f)
            {
                _probeAt = -1f;
                var system = EventSystem.current;
                var picked = system != null ? system.currentSelectedGameObject : null;
                Plugin.Trace("[dock] after click: focus " + _input.isFocused + ", selected " + (picked != null ? picked.name : "nothing")
                    + ", interactable " + _input.interactable);
            }
        }

        private static void Keys()
        {
            if (_input == null || !Active) return;
            Outside();
            Picked();
            Probe();
            if (_eat)
            {
                _eat = false;
                if (_input.text.Trim().Length == 0 && _input.text.Length > 0) _input.text = "";
            }
            if (_snap > 0) { _snap--; End(); }
            if (_input.text.Length > 0) _emptyAt = Time.unscaledTime;
            bool wasEmpty = _wasEmpty;
            _wasEmpty = _input.text.Length == 0;
            if (_to > 0 && _input.text.Length == 0 && Input.GetKey(KeyCode.Backspace)
                && ((Input.GetKeyDown(KeyCode.Backspace) && wasEmpty) || Time.unscaledTime - _emptyAt > 0.25f))
            {
                _to = 0;
                _toName = "";
                _emptyAt = Time.unscaledTime;
                Chip();
                Plugin.Trace("[dock] recipient cleared by key");
            }
            if (_all)
            {
                _all = false;
                if (Clean().Length > 0) { Send(EChatMessageType.MSG_COMMON); return; }
            }
            if (_want)
            {
                _want = false;
                if (Clean().Length > 0) { Send(EChatMessageType.MSG_PRIVATE); return; }
            }
            bool shiftDown = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
            if (shiftDown && Input.GetKey(KeyCode.Space) && _input.isFocused && _to > 0 && Clean().Length > 0)
            {
                Plugin.Trace("[dock] shift pressed while space is held");
                _want = true;
                return;
            }
            if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter)) return;
            if (ActionAsk.Asking || Roster.Asking || CultPotions.Asking || Ingots.Asking || TravelEnter.Asking || ScoutEnter.Asking) return;

            if (_input.isFocused)
            {
                if (_input.text.Trim().Length == 0) return;
                _all = true;
                return;
            }
            var picked = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (picked != null && picked.GetComponent<InputField>() != null) return;
            if (WalkKeys.Busy) return;
            Focus();
        }

        private static int? Addressee => _to > 0 ? _to : (int?)null;

        private static void Send(EChatMessageType kind)
        {
            try
            {
                string text = _input != null ? _input.text.Trim() : "";
                if (text.Length == 0) return;

                BaseRequest request;
                switch (kind)
                {
                    case EChatMessageType.MSG_PRIVATE:
                        if (_to <= 0) return;
                        request = new ChatRequest(_to, EChatMessageType.MSG_PRIVATE, text);
                        break;
                    case EChatMessageType.MSG_CLAN:
                        request = new ClanChatRequest(Addressee, false, text);
                        break;
                    case EChatMessageType.MSG_ALLIANCE:
                        request = new ClanChatRequest(Addressee, true, text);
                        break;
                    case EChatMessageType.MSG_TEAM:
                        request = new ChatRequest(Addressee, EChatMessageType.MSG_TEAM, text);
                        break;
                    default:
                        request = new ChatRequest(Addressee, EChatMessageType.MSG_COMMON, text);
                        break;
                }
                NetworkConnection.Instance.SendRequest(request);
                if (kind != EChatMessageType.MSG_PRIVATE && _to > 0) Note(text);
                _input.text = "";
                if (_to > 0) { _to = 0; _toName = ""; }
                Chip();
                Focus();
            }
            catch (Exception e) { Plugin.Warn("[dock] send: " + e.Message); }
        }

        private static void Pick(bool on)
        {
            _chipPicked = on;
            if (_chipMark != null)
            {
                if (on) Measure();
                if (_chipMark.gameObject.activeSelf != on) _chipMark.gameObject.SetActive(on);
            }
            if (!on) return;
            ChatPick.Drop();
            if (_input != null && _input.isFocused) _input.DeactivateInputField();
        }

        private static void Measure()
        {
            if (_chipText == null || _chipMark == null) return;
            var settings = _chipText.GetGenerationSettings(Vector2.zero);
            float scale = _chipText.pixelsPerUnit > 0f ? _chipText.pixelsPerUnit : 1f;
            float wide = _chipText.cachedTextGeneratorForLayout.GetPreferredWidth(_toName, settings) / scale;
            float high = _chipText.cachedTextGeneratorForLayout.GetPreferredHeight(_toName, settings) / scale;
            var rt = (RectTransform)_chipMark.transform;
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(wide, high);
        }

        private static void Picked()
        {
            if (!_chipPicked) return;
            if (_to <= 0 || ((Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)) && !_chipHover))
            {
                Pick(false);
                return;
            }
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl)
            {
                if (!Input.GetKeyDown(KeyCode.C)) return;
                GUIUtility.systemCopyBuffer = _toName;
                Plugin.Trace("[dock] recipient nick copied");
                return;
            }
            string typed = Input.inputString;
            if (string.IsNullOrEmpty(typed)) return;
            var keep = new StringBuilder();
            foreach (char c in typed) if (!char.IsControl(c)) keep.Append(c);
            Pick(false);
            if (keep.Length > 0) Type(keep.ToString());
            else Focus();
        }

        private static void Inset(float left)
        {
            if (_input == null) return;
            var text = _input.textComponent != null ? _input.textComponent.rectTransform : null;
            var hint = _input.placeholder != null ? _input.placeholder.rectTransform : null;
            if (text != null) text.offsetMin = new Vector2(9f + left, text.offsetMin.y);
            if (hint != null) hint.offsetMin = new Vector2(9f + left, hint.offsetMin.y);
        }

        private static string Clean()
        {
            string body = _input.text != null ? _input.text.Trim() : "";
            if (_input.text != body)
            {
                _input.text = body;
            }
            _eat = true;
            return body;
        }

        private static void Ended(string text)
        {
            try
            {
                if (!Input.GetKeyDown(KeyCode.Return) && !Input.GetKeyDown(KeyCode.KeypadEnter)
                    && !Input.GetKey(KeyCode.Return) && !Input.GetKey(KeyCode.KeypadEnter)) return;
                if (text == null || text.Trim().Length == 0) return;
                _all = true;
            }
            catch (Exception e) { Plugin.Caught("[dock] end of input: " + e.Message); }
        }

        private static string Flat(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            bool dirty = false;
            foreach (char c in text) if (c < ' ') { dirty = true; break; }
            if (!dirty) return text;
            var sb = new StringBuilder(text.Length);
            foreach (char c in text) sb.Append(c < ' ' ? ' ' : c);
            return sb.ToString();
        }

        private static void Typed(string now)
        {
            try
            {
                string clean = Flat(now);
                if (clean != now)
                {
                    if (_input != null) _input.text = clean;
                    return;
                }
            }
            catch (Exception e) { Plugin.Caught("[dock] typing: " + e.Message); }
        }

        private static GameObject Sieve(RectTransform host)
        {
            if (host == null) return null;
            var go = new GameObject("seek", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(InputField));
            go.transform.SetParent(host, false);
            OnlineWindow.Place((RectTransform)go.transform, Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-176f, -26f), new Vector2(-18f, -6f));
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            go.GetComponent<Outline>().effectDistance = new Vector2(1f, -1f);

            var text = OnlineWindow.Label(go.transform, "", 11, FontStyle.Normal, WardrobeLook.Bright);
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            OnlineWindow.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(7f, 0f), new Vector2(-7f, 0f));

            var hint = OnlineWindow.Label(go.transform, Lang.T("искать в ленте"), 11, FontStyle.Normal, WardrobeLook.Faint);
            hint.alignment = TextAnchor.MiddleLeft;
            hint.verticalOverflow = VerticalWrapMode.Overflow;
            hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            hint.raycastTarget = false;
            OnlineWindow.Place(hint.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(7f, 0f), new Vector2(-7f, 0f));

            _seekField = go.GetComponent<InputField>();
            _seekField.onValueChanged.AddListener(Seeking);
            _seekField.targetGraphic = back;
            _seekField.textComponent = text;
            _seekField.placeholder = hint;
            _seekField.lineType = InputField.LineType.SingleLine;
            _seekField.characterLimit = 60;
            WardrobeLook.Style(_seekField);
            go.SetActive(false);
            return go;
        }

        private static InputField Field(Transform host)
        {
            var go = new GameObject("input", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(InputField), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var back = go.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            go.GetComponent<Outline>().effectDistance = new Vector2(1f, -1f);
            var size = go.GetComponent<LayoutElement>();
            size.flexibleWidth = 1f;
            size.minWidth = 170f;

            var text = OnlineWindow.Label(go.transform, "", 13, FontStyle.Normal, WardrobeLook.Bright);
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            OnlineWindow.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(9f, 1f), new Vector2(-9f, -1f));

            var hint = OnlineWindow.Label(go.transform, Lang.T("написать в чат"), 13, FontStyle.Normal, WardrobeLook.Faint);
            hint.alignment = TextAnchor.MiddleLeft;
            hint.verticalOverflow = VerticalWrapMode.Overflow;
            hint.horizontalOverflow = HorizontalWrapMode.Overflow;
            hint.raycastTarget = false;
            OnlineWindow.Place(hint.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(9f, 1f), new Vector2(-9f, -1f));

            var field = go.GetComponent<InputField>();
            field.onValueChanged.AddListener(Typed);
            field.onEndEdit.AddListener(Ended);
            field.targetGraphic = back;
            field.textComponent = text;
            field.placeholder = hint;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = 300;
            WardrobeLook.Style(field);
            return field;
        }
    }
}
