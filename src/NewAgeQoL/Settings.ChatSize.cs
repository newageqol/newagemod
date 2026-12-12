using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Settings
    {
        private sealed class ChatSampleRow : RowDef { }

        private static TextMeshProUGUI _sample;
        private static LayoutElement _sampleRow;
        private static float _sampleWide = -1f;

        private static List<RowDef> ChatSize() => new List<RowDef>
        {
            new Header { Title = Lang.T("Текст чата") },
            Plugin.CfgChatTextScale == null ? null : new SliderRow
            {
                Title = Lang.T("Размер текста сообщений"),
                Cfg = Plugin.CfgChatTextScale,
                Entry = Plugin.CfgChatTextScale,
                Min = ChatDock.LeastScale,
                Max = ChatDock.MostScale,
                Mark = 1f,
            },
            new ChatSampleRow { Title = "" },
        };

        private static void ChatSample(GameObject row, LayoutElement le)
        {
            le.minHeight = le.preferredHeight = RowH * 2f;
            var paperGo = new GameObject("ChatSample", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            paperGo.transform.SetParent(row.transform, false);
            OnlineWindow.Place((RectTransform)paperGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var paper = paperGo.GetComponent<Image>();
            paper.sprite = OnlineWindow.Rounded(8);
            paper.type = Image.Type.Sliced;
            paper.color = WardrobeLook.Field;
            paper.raycastTarget = false;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(paperGo.transform, false);
            OnlineWindow.Place((RectTransform)textGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(8f, 4f), new Vector2(-8f, -4f));
            var text = textGo.GetComponent<TextMeshProUGUI>();
            var ink = ChatDock.ChatInk;
            if (ink != null)
            {
                text.font = ink.font;
                text.fontSharedMaterial = ink.fontSharedMaterial;
                text.color = ink.color;
            }
            text.alignment = TextAlignmentOptions.TopLeft;
            text.richText = true;
            text.raycastTarget = false;
            text.text = "[12:00] <color=#5FA8D3><u>" + Lang.T("Игрок") + "</u></color>: " + Lang.T("Так будет выглядеть текст в чате.")
                + "\n<color=#D9534F>[12:01] " + Lang.T("Пример системного сообщения в чате.") + "</color>";

            _sample = text;
            _sampleRow = le;
            _sampleWide = -1f;
            Sample();
        }

        private static void Sample()
        {
            if (_sample == null || _sampleRow == null) return;
            var ink = ChatDock.ChatInk;
            float k = 1f;
            if (ink != null)
            {
                float chat = Mathf.Abs(ink.transform.lossyScale.y), here = Mathf.Abs(_sample.transform.lossyScale.y);
                if (chat > 0.0001f && here > 0.0001f) k = chat / here;
            }
            float size = ChatDock.TextSize * k;
            float wide = _sample.rectTransform.rect.width;
            if (Mathf.Abs(_sample.fontSize - size) < 0.01f && Mathf.Abs(wide - _sampleWide) < 0.5f) return;
            _sample.fontSize = size;
            _sampleWide = wide;
            float tall = wide > 1f ? _sample.GetPreferredValues(_sample.text, wide, 0f).y : size * 3f;
            float want = Mathf.Max(RowH, Mathf.Ceil(tall + 12f));
            if (Mathf.Abs(_sampleRow.preferredHeight - want) < 0.5f) return;
            _sampleRow.minHeight = _sampleRow.preferredHeight = want;
            if (_sampleRow.transform.parent is RectTransform list) LayoutRebuilder.MarkLayoutForRebuild(list);
        }
    }
}
