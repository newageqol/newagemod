using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Report
    {
        private static void Say(string text)
        {
            if (_state != null) _state.text = text;
            Journal.Trace("[report] " + text);
        }

        private static void Marks()
        {
            if (_listRt == null) return;
            for (int i = _listRt.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(_listRt.GetChild(i).gameObject);

            if (Files.Count == 0)
            {
                var none = Ui.Label(_listRt, Lang.T("вложений нет — картинку можно вставить по Ctrl+V"), 12, FontStyle.Normal,
                    Theme.Faint);
                Ui.Place(none.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -LineH), Vector2.zero);
                none.alignment = TextAnchor.MiddleLeft;
                none.raycastTarget = false;
            }
            else for (int i = 0; i < Files.Count; i++) Line(i);

            Lay();
        }

        private static void Line(int at)
        {
            var one = Files[at];
            var go = new GameObject("file", typeof(RectTransform));
            go.transform.SetParent(_listRt, false);
            Ui.Place((RectTransform)go.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -(at + 1) * LineH), new Vector2(0f, -at * LineH));

            var killGo = new GameObject("kill", typeof(RectTransform), typeof(Image), typeof(Button));
            killGo.transform.SetParent(go.transform, false);
            var krt = (RectTransform)killGo.transform;
            krt.anchorMin = krt.anchorMax = new Vector2(0f, 0.5f);
            krt.pivot = new Vector2(0f, 0.5f);
            krt.sizeDelta = new Vector2(16f, 16f);
            krt.anchoredPosition = Vector2.zero;
            var back = killGo.GetComponent<Image>();
            back.color = Theme.Danger;
            back.sprite = Ui.Rounded(6);
            back.type = Image.Type.Sliced;
            var cross = Ui.Label(killGo.transform, "×", 14, FontStyle.Bold, Theme.DangerText);
            cross.alignment = TextAnchor.MiddleCenter;
            cross.raycastTarget = false;
            Ui.Place(cross.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 1f));
            var press = killGo.GetComponent<Button>();
            press.targetGraphic = back;
            var colors = press.colors;
            colors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
            press.colors = colors;
            var item = one;
            press.onClick.AddListener(() =>
            {
                if (_busy) return;
                Files.Remove(item);
                Marks();
                Say(Lang.F("Убрал: {0}", item.Name));
                Focus();
            });

            var label = Ui.Label(go.transform, one.Name + "  —  " + Size(one.Data.Length), 12, FontStyle.Bold,
                Theme.Bright);
            label.alignment = TextAnchor.MiddleLeft;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(22f, 0f), Vector2.zero);
        }

        private static void Lay()
        {
            if (_panel == null) return;
            int rows = Math.Max(1, Files.Count);
            float listTop = HeadH + FieldH + 8f;
            float listH = rows * LineH;
            float rowTop = listTop + listH + 10f;
            float stateTop = rowTop + ButtonH + 8f;
            float high = stateTop + 22f + 12f;
            var size = new Vector2(PanelW, high);
            if (_panel.sizeDelta != size) _panel.sizeDelta = size;
            Slot(_fieldRt, HeadH, FieldH);
            Slot(_listRt, listTop, listH);
            Slot(_rowRt, rowTop, ButtonH);
            Slot(_stateRt, stateTop, 22f);
        }

        private static void Slot(RectTransform rt, float fromTop, float high)
        {
            if (rt == null) return;
            Ui.Place(rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(14f, -(fromTop + high)), new Vector2(-14f, -fromTop));
        }

        private static void Build()
        {
            Close();
            var canvas = CanvasFactory.GenerateCanvas(ECanvasType.UserMenuWindow);
            _canvasGo = canvas.gameObject;

            _panelGo = new GameObject("QoLReport", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(canvas.transform, false);
            _panel = (RectTransform)_panelGo.transform;
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 1f);
            _panel.sizeDelta = new Vector2(PanelW, HeadH + FieldH + 120f);
            _panel.anchoredPosition = new Vector2(0f, (HeadH + FieldH + 120f) * 0.5f);
            var back = _panelGo.GetComponent<Image>();
            back.color = Theme.Window;
            back.sprite = Ui.Rounded(16);
            back.type = Image.Type.Sliced;
            var edge = _panelGo.GetComponent<Outline>();
            edge.effectColor = Theme.Edge;
            edge.effectDistance = new Vector2(1f, -1f);

            var dragGo = new GameObject("drag", typeof(RectTransform), typeof(Image), typeof(DragMove));
            dragGo.transform.SetParent(_panelGo.transform, false);
            Ui.Place((RectTransform)dragGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -TopH), Vector2.zero);
            dragGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.03f);
            var mover = dragGo.GetComponent<DragMove>();
            mover.Target = _panel;
            mover.Canvas = canvas;

            var title = Ui.Label(_panelGo.transform, Lang.T("Сообщить об ошибке мода"), 17, FontStyle.Bold, Theme.Bright);
            Ui.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(14f, -32f), new Vector2(-52f, -8f));
            title.alignment = TextAnchor.MiddleLeft;
            title.raycastTarget = false;

            Ui.MakeCloseButton(_panelGo.transform, Close);

            var hint = Ui.Label(_panelGo.transform,
                Lang.T("Опиши, что случилось и что делал перед этим. Журналы мода и боёв уйдут вместе с отчётом. Картинку можно вставить прямо из буфера по Ctrl+V или добавить файлом. Настройки и пароли в отчёт не попадают."),
                13, FontStyle.Normal, Theme.Label);
            Ui.Place(hint.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(14f, -94f), new Vector2(-72f, -38f));
            hint.alignment = TextAnchor.UpperLeft;
            hint.raycastTarget = false;

            _told = Field(_panelGo.transform);
            _fieldRt = (RectTransform)_told.transform;

            var listGo = new GameObject("files", typeof(RectTransform));
            listGo.transform.SetParent(_panelGo.transform, false);
            _listRt = (RectTransform)listGo.transform;

            var rowGo = new GameObject("buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(_panelGo.transform, false);
            _rowRt = (RectTransform)rowGo.transform;
            var row = rowGo.GetComponent<HorizontalLayoutGroup>();
            row.spacing = 12f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            Fixed(Ui.PlainButton(rowGo.transform, Lang.T("Выбрать файлы"), Choose, false));
            var send = Ui.PlainButton(rowGo.transform, Lang.T("Отправить"), Go, false);
            Fixed(send);
            send.GetComponent<Image>().color = Theme.Accent;
            var sendText = send.GetComponentInChildren<Text>();
            if (sendText != null) sendText.color = Theme.OnAccent;

            _state = Ui.Label(_panelGo.transform, "", 13, FontStyle.Normal, Theme.Label);
            _state.alignment = TextAnchor.MiddleLeft;
            _state.raycastTarget = false;
            _stateRt = _state.rectTransform;

            _panelGo.AddComponent<ReportKeys>();
            Marks();
            Focus();
        }

        private static void Fixed(RectTransform button)
        {
            var fit = button.gameObject.AddComponent<LayoutElement>();
            fit.minWidth = fit.preferredWidth = ButtonW;
            fit.minHeight = fit.preferredHeight = ButtonH;
        }

        private static InputField Field(Transform host)
        {
            var go = new GameObject("told", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(InputField));
            go.transform.SetParent(host, false);
            var back = go.GetComponent<Image>();
            back.color = Theme.Field;
            back.sprite = Ui.Rounded(8);
            back.type = Image.Type.Sliced;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = Theme.FieldEdge;
            edge.effectDistance = new Vector2(1f, -1f);

            var text = Ui.Label(go.transform, "", 15, FontStyle.Normal, Theme.Bright);
            text.alignment = TextAnchor.UpperLeft;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 8f), new Vector2(-10f, -8f));

            var ph = Ui.Label(go.transform, Lang.T("Что случилось, что делал перед этим, повторяется ли"), 15, FontStyle.Normal, Theme.Faint);
            ph.alignment = TextAnchor.UpperLeft;
            ph.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(ph.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 8f), new Vector2(-10f, -8f));

            var input = go.GetComponent<InputField>();
            input.targetGraphic = back;
            input.textComponent = text;
            input.placeholder = ph;
            input.lineType = InputField.LineType.MultiLineNewline;
            input.characterLimit = 2000;
            input.caretColor = Theme.Bright;
            input.customCaretColor = true;
            return input;
        }
    }
}
