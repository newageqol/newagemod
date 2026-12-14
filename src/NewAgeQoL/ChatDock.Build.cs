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
        private static void Drop()
        {
            CombatBar.Drop();
            _to = 0;
            _toName = "";
            if (_canvasGo == null && Raises.Count == 0) return;
            try
            {
                ChatPick.Forget();
                if (_view != null) _view.OnContentLinkClick -= Clicked;
                Unbind();
                if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            }
            catch (Exception e) { Plugin.Caught("[dock] teardown: " + e.Message); }
            _canvasGo = null;
            _canvas = null;
            _root = null;
            _sheet = null;
            _hat = null;
            _hatRim = null;
            _wingL = null;
            _wingLRim = null;
            _wingR = null;
            _wingRRim = null;
            _view = null;
            _ink = null;
            _tabsRt = null;
            _viewRt = null;
            _rowsHost = null;
            Unbind();
            _listTabsRt = null;
            _boxRt = null;
            for (int i = 0; i < ListSheets.Length; i++) { ListSheets[i] = null; ListLabels[i] = null; }
            _input = null;
            _chip = null;
            _chipText = null;
            _chipBack = null;
            _chipMark = null;
            _chipPicked = false;
            _chipHover = false;
            _tipGo = null;
            _tipText = null;
            _clock = null;
            _count = null;
            _shown = "";
            for (int i = 0; i < Values.Length; i++)
            {
                Values[i] = null; Fills[i] = null; Marks[i] = null; Fitted[i] = null; FitRoom[i] = 0f;
            }
            _levelRow = null;
            _levelBar = null;
            _levelTip = false;
            _levelSaid = null;
            for (int i = 0; i < Sheets.Length; i++) { Sheets[i] = null; SheetLabels[i] = null; }
            _seekGo = null;
            _seekField = null;
            _seekButton = null;
            _seek = "";
            Found.Clear();
            Lift(0f, true);
            Raises.Clear();
            Homes.Clear();
        }

        private static void Build()
        {
            if (VisualPrefabsHolder.Instance == null) return;
            try
            {
                _canvasGo = new GameObject("QoLChatDock", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                Curtain.Stage(_canvasGo, true);
                UnityEngine.Object.DontDestroyOnLoad(_canvasGo);
                var canvas = _canvasGo.GetComponent<Canvas>();
                _canvas = canvas;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 250;
                var scaler = _canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 1f;
                UiScale.Own(scaler);

                var panel = new GameObject("panel", typeof(RectTransform));
                panel.transform.SetParent(_canvasGo.transform, false);
                _root = (RectTransform)panel.transform;
                _hatRim = Layer("tab rim", WardrobeLook.Edge, false);
                _wingLRim = Layer("my effects rim", WardrobeLook.Edge, false);
                _wingRRim = Layer("picked effects rim", WardrobeLook.Edge, false);
                _sheet = Layer("back", WardrobeLook.Window, true);
                OnlineWindow.Place(_sheet, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                _hat = Layer("tab", WardrobeLook.Window, false);
                _wingL = Layer("my effects", WardrobeLook.Window, false);
                _wingR = Layer("picked effects", WardrobeLook.Window, false);
                Hat(0f, 0f);

                Bars(_root);
                Middle(_root);
                Players(_root);
                Show(_tab);
                Chip();
                Plugin.Trace("[dock] panel built");
            }
            catch (Exception e)
            {
                Plugin.Fault("[dock] panel build: " + e.Message);
                Drop();
            }
        }

        private static void Bars(RectTransform host)
        {
            var box = new GameObject("bars", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            box.transform.SetParent(host, false);
            OnlineWindow.Place((RectTransform)box.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(Pad, Pad + Sink), new Vector2(Pad + BarsWidth, -Pad));
            var back = box.GetComponent<Image>();
            back.color = WardrobeLook.Card;
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;

            var group = box.GetComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(6, 6, 4, 4);
            group.spacing = RowGap;
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;

            for (int i = 0; i < Values.Length; i++) Bar(box.transform, i);
            box.SetActive(true);
        }

        private static Sprite Mark(int index)
        {
            switch (index)
            {
                case 1: return Icons.Drop();
                case 2: return Icons.Bolt();
                case 3: return Icons.Mushroom();
                case 4: return Icons.Burst();
                default: return Icons.Heart();
            }
        }

        private static void Bar(Transform host, int index)
        {
            var row = new GameObject("row", typeof(RectTransform), typeof(LayoutElement), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(host, false);
            var size = row.GetComponent<LayoutElement>();
            size.preferredHeight = 19f;
            size.minHeight = 16f;
            var line = row.GetComponent<HorizontalLayoutGroup>();
            line.spacing = 6f;
            line.childAlignment = TextAnchor.MiddleLeft;
            line.childControlWidth = true;
            line.childControlHeight = true;
            line.childForceExpandWidth = false;
            line.childForceExpandHeight = true;

            var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconGo.transform.SetParent(row.transform, false);
            var icon = iconGo.GetComponent<Image>();
            var mark = Mark(index);
            icon.sprite = mark != null ? mark : OnlineWindow.Rounded(8);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = Paints[index];
            Marks[index] = icon;
            var ile = iconGo.GetComponent<LayoutElement>();
            ile.preferredWidth = 15f; ile.minWidth = 15f;
            ile.preferredHeight = 15f; ile.minHeight = 15f;

            var barGo = new GameObject("bar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            barGo.transform.SetParent(row.transform, false);
            var hollow = barGo.GetComponent<Image>();
            hollow.color = WardrobeLook.Field;
            hollow.sprite = OnlineWindow.Rounded(8);
            hollow.type = Image.Type.Sliced;
            var ble = barGo.GetComponent<LayoutElement>();
            ble.flexibleWidth = 1f;
            ble.minWidth = 92f;

            var fill = new GameObject("fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(barGo.transform, false);
            var frt = (RectTransform)fill.transform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 1f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);
            var paint = fill.GetComponent<Image>();
            paint.color = Paints[index];
            paint.sprite = OnlineWindow.Rounded(8);
            paint.type = Image.Type.Sliced;
            paint.raycastTarget = false;
            Fills[index] = frt;

            var value = OnlineWindow.Label(barGo.transform, "", BarFont, FontStyle.Bold, WardrobeLook.Bright);
            value.raycastTarget = false;
            value.horizontalOverflow = HorizontalWrapMode.Overflow;
            value.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = value.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1f, -1f);
            OnlineWindow.Place(value.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            Values[index] = value;
            Fitted[index] = null;
            FitRoom[index] = 0f;
            if (index != 4) return;
            _levelRow = row;
            _levelBar = (RectTransform)barGo.transform;
            var hover = barGo.AddComponent<HoverWatch>();
            hover.OnEnter = () => { _levelTip = true; _levelSaid = Left(); ShowTip(_levelBar, _levelSaid); };
            hover.OnExit = () => { _levelTip = false; _levelSaid = null; HideTip(); };
        }

        private static void Middle(RectTransform host)
        {
            float leftPad = Pad + BarsWidth + Gap;
            var mid = new GameObject("chat", typeof(RectTransform));
            mid.transform.SetParent(host, false);
            OnlineWindow.Place((RectTransform)mid.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(leftPad, Pad + Sink), new Vector2(-(Pad + ListWidth + Gap), -Pad));

            var view = new GameObject("view", typeof(RectTransform), typeof(Image));
            view.transform.SetParent(mid.transform, false);
            OnlineWindow.Place((RectTransform)view.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, InputHeight + 4f), Vector2.zero);
            _viewRt = (RectTransform)view.transform;
            Tabs(host, leftPad);
            var paper = view.GetComponent<Image>();
            paper.color = WardrobeLook.Field;
            paper.sprite = OnlineWindow.Rounded(8);
            paper.type = Image.Type.Sliced;

            try
            {
                var prefab = VisualPrefabsHolder.Instance.ChatPanelContentPrefab;
                if (prefab != null)
                {
                    _view = UnityEngine.Object.Instantiate(prefab).GetComponent<ChatPanelContent>();
                    _view.transform.SetParent(view.transform, false);
                    var vrt = _view.transform as RectTransform;
                    if (vrt != null)
                        OnlineWindow.Place(vrt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                            new Vector2(4f, 4f), new Vector2(-4f, -4f));
                    _view.OnContentLinkClick += Clicked;
                    Smaller(_view);
                    _ink = AccessTools.Field(typeof(ChatPanelContent), "Text")?.GetValue(_view) as TMP_Text;
                    if (_ink != null) Smiles.Fit(_ink.font);
                    Ink();
                    ChatPick.Attach(_view);
                    Draggable(_view);
                }
            }
            catch (Exception e) { Plugin.Fault("[dock] chat window: " + e.Message); }

            _seekGo = Sieve(_viewRt);
            SeekShow(_tab == 1);

            var line = new GameObject("line", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            line.transform.SetParent(mid.transform, false);
            OnlineWindow.Place((RectTransform)line.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, InputHeight));
            var inputRow = line.GetComponent<HorizontalLayoutGroup>();
            inputRow.spacing = 4f;
            inputRow.childAlignment = TextAnchor.MiddleLeft;
            inputRow.childControlWidth = true;
            inputRow.childControlHeight = true;
            inputRow.childForceExpandWidth = false;
            inputRow.childForceExpandHeight = true;

            _input = Field(line.transform);
            _chip = Chip(_input.transform);

            var keys = new GameObject("keys", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            keys.transform.SetParent(_root, false);
            OnlineWindow.Place((RectTransform)keys.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-(Pad + ListWidth), Pad + Sink), new Vector2(-(Pad + 46f), Pad + Sink + InputHeight));
            var keyRow = keys.GetComponent<HorizontalLayoutGroup>();
            keyRow.spacing = KeyGap;
            keyRow.childAlignment = TextAnchor.MiddleLeft;
            keyRow.childControlWidth = true;
            keyRow.childControlHeight = true;
            keyRow.childForceExpandWidth = false;
            keyRow.childForceExpandHeight = true;

            Tip(Pic(keys.transform, Icons.Enter(), () => Send(EChatMessageType.MSG_COMMON), WardrobeLook.OnAccent, WardrobeLook.Accent), Lang.T("Всем (Enter)"));
            Tip(Key(keys.transform, Lang.T("К"), KeySide, () => Send(EChatMessageType.MSG_CLAN)), Lang.T("В клан"));
            Tip(Key(keys.transform, Lang.T("А"), KeySide, () => Send(EChatMessageType.MSG_ALLIANCE)), Lang.T("В альянс"));
            Tip(Pic(keys.transform, Icons.Head(), () => Send(EChatMessageType.MSG_PRIVATE)), Lang.T("Приватное сообщение (Пробел+Shift)"));
            Button faces = null;
            faces = Pic(keys.transform, Smiles.Icon(), () => Smiles.Toggle((RectTransform)faces.transform), Color.white);
            Tip(faces, Lang.T("Смайлики"));
            Tip(Pic(keys.transform, Icons.Bin(), WipeOpen, WardrobeLook.Label), Lang.T("Очистить открытую вкладку"));
        }

        private static void Ink()
        {
            if (_ink == null) return;
            var want = ChatColors.Base;
            if (_ink.color != want) _ink.color = want;
        }

        private static void Tabs(RectTransform host, float leftPad)
        {
            var row = new GameObject("tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(host, false);
            var strip = row.GetComponent<HorizontalLayoutGroup>();
            strip.spacing = 3f;
            strip.childAlignment = TextAnchor.MiddleLeft;
            strip.childControlWidth = true;
            strip.childControlHeight = true;
            strip.childForceExpandWidth = false;
            strip.childForceExpandHeight = true;

            Sheets[0] = Sheet(row.transform, Lang.T("Чат"), 0, 40f);
            Sheets[1] = Sheet(row.transform, Lang.T("Системные"), 1, 64f);
            _seekButton = Leaf(row.transform, Lang.T("Поиск"), 46f, out _seekLabel);
            _seekButton.onClick.AddListener(SeekOpen);
            SeekPaint();
            _tabsRt = (RectTransform)row.transform;
            _tabsPad = leftPad;
            Aim(SideButtons.InCombat(), true);
        }

        private static void Aim(bool down, bool force)
        {
            if (_tabsRt == null || _viewRt == null) return;
            if (!force && down == _tabsDown) return;
            _tabsDown = down;
            float right = -(Pad + ListWidth + Gap);
            if (down)
            {
                OnlineWindow.Place(_tabsRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(_tabsPad, -(Pad + TabHigh)), new Vector2(right, -Pad));
                _viewRt.offsetMax = new Vector2(0f, -TabHigh);
            }
            else
            {
                OnlineWindow.Place(_tabsRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(_tabsPad, 0f), new Vector2(right, TabHigh));
                _viewRt.offsetMax = Vector2.zero;
            }
            foreach (var tab in Sheets)
            {
                var back = tab != null ? tab.GetComponent<Image>() : null;
                if (back != null) back.sprite = Hood(down);
            }
            var seekHood = _seekButton != null ? _seekButton.GetComponent<Image>() : null;
            if (seekHood != null) seekHood.sprite = Hood(down);
        }
    }
}
