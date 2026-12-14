using System;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Changelog
    {
        internal static void Toggle()
        {
            if (_canvasGo != null) { Close(); return; }
            try { Build(); }
            catch (Exception e) { Plugin.Fault("[changelog] window: " + e); Close(); }
        }

        internal static void Close()
        {
            try
            {
                if (_panelGo != null) UnityEngine.Object.Destroy(_panelGo);
                if (_canvasGo != null) CanvasFactory.ReleaseCanvas(ECanvasType.MessageBox, _canvasGo);
            }
            catch { if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo); }
            _canvasGo = null;
            _panelGo = null;
            _state = null;
            _action = null;
            _actionText = null;
            _shownAny = false;
        }

        private static void Greet()
        {
            if (_greeted || Plugin.CfgSeenVersion == null) return;
            if (!SideButtons.InWorld() || SideButtons.InCombat()) return;
            if (VisualPrefabsHolder.Instance == null) return;
            _greeted = true;
            if (Plugin.CfgSeenVersion.Value == Plugin.Version) return;
            Plugin.CfgSeenVersion.Value = Plugin.Version;
            Plugin.Log?.LogInfo("[changelog] version " + Plugin.Version + " - showing the changelog");
            Toggle();
        }

        internal static void Tick()
        {
            Greet();
            if (_state == null) return;
            var stage = Updater.State;
            string message = Updater.Message;
            if (_shownAny && stage == _shownStage && message == _shownMessage) return;
            _shownAny = true;
            _shownStage = stage;
            _shownMessage = message;
            bool done = stage == Updater.Stage.Done;
            _state.text = done ? message : Lang.F("Установлена версия {0}", Plugin.Version) + " · " + message;
            _state.color = done ? WardrobeLook.Good : WardrobeLook.Label;
            if (_action == null || _actionText == null) return;
            bool offer = Updater.CanUpdate;
            bool busy = stage == Updater.Stage.Checking || stage == Updater.Stage.Downloading;
            _action.gameObject.SetActive(!done);
            _action.interactable = !busy;
            _actionText.text = offer ? Lang.T("Обновить") : Lang.T("Проверить");
        }

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            Close();
            return true;
        }

        private static void Build()
        {
            Close();
            var canvas = CanvasFactory.GenerateCanvas(ECanvasType.MessageBox);
            _canvasGo = canvas.gameObject;

            _panelGo = new GameObject("QoLChangelog", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(canvas.transform, false);
            var prt = (RectTransform)_panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = ChangelogView.Size(canvas);
            prt.anchoredPosition = Vector2.zero;
            var area = canvas.transform as RectTransform;
            if (area != null) prt.position = area.TransformPoint(area.rect.center);
            var pimg = _panelGo.GetComponent<Image>();
            pimg.color = WardrobeLook.Window;
            pimg.sprite = OnlineWindow.Rounded(16);
            pimg.type = Image.Type.Sliced;
            var outline = _panelGo.GetComponent<Outline>();
            outline.effectColor = WardrobeLook.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var dragGo = new GameObject("drag", typeof(RectTransform), typeof(Image), typeof(DragMove));
            dragGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)dragGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), Vector2.zero);
            dragGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            var mover = dragGo.GetComponent<DragMove>();
            mover.Target = prt;
            mover.Canvas = canvas;

            var title = OnlineWindow.Label(_panelGo.transform, Lang.T("Что нового в моде"), 24, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(18f, -50f), new Vector2(-70f, -8f));
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;

            OnlineWindow.MakeCloseButton(_panelGo.transform, Close);

            var barGo = new GameObject("bar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)barGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(16f, -114f), new Vector2(-16f, -64f));
            var hlg = barGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.padding = new RectOffset(0, 0, 3, 3);
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            _state = OnlineWindow.Label(barGo.transform, Lang.F("Установлена версия {0}", Plugin.Version), 15, FontStyle.Normal, WardrobeLook.Label);
            _state.alignment = TextAnchor.MiddleLeft;
            _state.horizontalOverflow = HorizontalWrapMode.Wrap;
            _state.verticalOverflow = VerticalWrapMode.Truncate;
            _state.resizeTextForBestFit = true;
            _state.resizeTextMinSize = 10;
            _state.resizeTextMaxSize = 15;
            var stateLe = _state.gameObject.AddComponent<LayoutElement>();
            stateLe.flexibleWidth = 1f;
            stateLe.minWidth = 120f;

            _action = MakeButton(barGo.transform, Lang.T("Проверить"), 132f, () =>
            {
                if (Updater.CanUpdate) Updater.Update(); else Updater.Check();
            });
            _actionText = _action.GetComponentInChildren<Text>(true);
            _shownAny = false;
            if (Updater.State == Updater.Stage.Idle) Updater.Check();
            Tick();

            var scrollGo = new GameObject("scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_panelGo.transform, false);
            var srt = (RectTransform)scrollGo.transform;
            OnlineWindow.Place(srt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(16f, 16f), new Vector2(-26f, -120f));
            var simg = scrollGo.GetComponent<Image>();
            simg.color = new Color(0f, 0f, 0f, 0.18f);
            simg.sprite = OnlineWindow.Rounded(10);
            simg.type = Image.Type.Sliced;
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            var contentGo = new GameObject("content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var cont = (RectTransform)contentGo.transform;
            cont.anchorMin = new Vector2(0f, 1f); cont.anchorMax = new Vector2(1f, 1f); cont.pivot = new Vector2(0.5f, 1f);
            cont.offsetMin = new Vector2(0f, 0f); cont.offsetMax = new Vector2(0f, 0f);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 14, 16);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var fit = contentGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = cont;
            scroll.viewport = srt;

            bool first = true;
            foreach (var entry in Entries)
            {
                ChangelogView.Entry(contentGo.transform, entry.Version, entry.Head, entry.Lines, first, entry.Version == Plugin.Version);
                first = false;
            }

            ChangelogView.Bar(_panelGo.transform, scroll, 110f);
            scroll.verticalNormalizedPosition = 1f;
        }

        private static Button MakeButton(Transform host, string text, float width, Action onClick)
        {
            var button = OnlineWindow.MakeGameButton(host, text, width, 42f, onClick);
            button.gameObject.name = "QoLUpdateButton";
            var image = button.targetGraphic as Image;
            if (image != null) image.color = WardrobeLook.Accent;
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.color = WardrobeLook.OnAccent;
            return button;
        }
    }
}
