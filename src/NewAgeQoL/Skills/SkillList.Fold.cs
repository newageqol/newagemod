using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed partial class SkillList
    {
        private static bool Folded => Options.SpellsFolded != null && Options.SpellsFolded.Value;

        internal static int SpellsAcross(int count)
        {
            return Mathf.Clamp(count, 1, SpellColumns);
        }

        internal static float SpellsWide(int count)
        {
            return SpellsAcross(count) * (Side + Gap) - Gap;
        }

        private void Flip()
        {
            if (Options.SpellsFolded == null) return;
            Options.SpellsFolded.Value = !Options.SpellsFolded.Value;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Place();
            Note();
            Journal.Trace(_tag + " panel " + (Folded ? "folded" : "unfolded"));
        }

        private void FoldBox(GameObject canvas)
        {
            var go = Box(canvas, "fold");

            var markGo = new GameObject("mark", typeof(RectTransform), typeof(Image));
            markGo.transform.SetParent(go.transform, false);
            var pic = markGo.GetComponent<Image>();
            pic.sprite = Icons.Chevron();
            pic.color = Theme.Accent;
            pic.preserveAspect = true;
            pic.raycastTarget = false;
            _foldMark = pic.rectTransform;
            _foldMark.anchorMin = _foldMark.anchorMax = new Vector2(0.5f, 0.5f);
            _foldMark.pivot = new Vector2(0.5f, 0.5f);
            _foldMark.sizeDelta = new Vector2(13f, 13f);

            _editNote = Ui.Label(go.transform, "", 13, FontStyle.Normal, Theme.Bright);
            _editNote.alignment = TextAnchor.MiddleRight;
            _editNote.horizontalOverflow = HorizontalWrapMode.Overflow;
            _editNote.raycastTarget = false;
            var noteEdge = _editNote.gameObject.AddComponent<Outline>();
            noteEdge.effectColor = new Color(0f, 0f, 0f, 0.9f);
            noteEdge.effectDistance = new Vector2(1f, -1f);
            var nrt = _editNote.rectTransform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 0.5f);
            nrt.pivot = new Vector2(1f, 0.5f);
            nrt.sizeDelta = new Vector2(10f, EditSide);
            nrt.anchoredPosition = new Vector2(-8f, 0f);
            Note();

            var watch = go.AddComponent<HoverWatch>();
            watch.OnEnter = () => { _foldHover = true; Note(); };
            watch.OnExit = () => { _foldHover = false; Note(); };
            go.GetComponent<Button>().onClick.AddListener(Flip);
            _foldGo = go;
            go.SetActive(false);
        }

        private static GameObject Box(GameObject canvas, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(EditSide, EditSide);
            var back = go.GetComponent<Image>();
            back.color = Theme.Card;
            back.sprite = Ui.Rounded(6);
            back.type = Image.Type.Sliced;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = Theme.FieldEdge;
            edge.effectDistance = new Vector2(2f, -2f);
            return go;
        }

        private static void Seat(GameObject go, bool show, Vector2 at)
        {
            if (go == null) return;
            if (go.activeSelf != show) go.SetActive(show);
            var rt = (RectTransform)go.transform;
            if (rt.anchoredPosition != at) rt.anchoredPosition = at;
        }

        private void Turn(bool open)
        {
            if (_foldMark == null) return;
            var turn = Quaternion.Euler(0f, 0f, open ? 90f : -90f);
            if (_foldMark.localRotation != turn) _foldMark.localRotation = turn;
        }
    }
}
