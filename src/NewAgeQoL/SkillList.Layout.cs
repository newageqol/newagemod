using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Transport.Messages.Responses.Combat.Buttons;
using Transport.Messages.Responses.Hints;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed partial class SkillList
    {
        private float Squeeze()
        {
            int count = Mathf.Max(1, Live.Count);
            float room = (CombatBar.SkillsWide + Gap) / count - Gap;
            return Mathf.Clamp(Mathf.Floor(room * 4f) / 4f, Narrowest, CombatBar.SmallSide);
        }

        private void Row()
        {
            var grid = _panelGo != null ? _panelGo.GetComponent<GridLayoutGroup>() : null;
            if (grid == null) return;
            bool strip = _tricks;
            float side = strip ? Squeeze() : Side;
            var cell = new Vector2(side, side);
            if (grid.cellSize != cell) grid.cellSize = cell;
            int fit = strip ? Mathf.Max(1, Mathf.FloorToInt((CombatBar.SkillsWide + Gap) / (side + Gap) + 0.01f)) : _things ? 1 : _spells ? Mathf.Clamp(Live.Count, 1, 9) : Columns;
            var corner = strip ? GridLayoutGroup.Corner.LowerLeft : GridLayoutGroup.Corner.UpperLeft;
            if (grid.constraintCount != fit) grid.constraintCount = fit;
            if (grid.startCorner != corner) grid.startCorner = corner;
        }

        private void Place()
        {
            if (_panelGo == null) return;
            Row();
            var prt = (RectTransform)_panelGo.transform;
            if (_tricks) { Strip(prt); return; }
            if (_potions) { Dock(prt); return; }
            if (_things) { Column(prt); return; }
            if (_spells) { Crown(prt); return; }
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0f, 1f);
            var spot = new Vector2(280f, -8f);
            if (prt.anchoredPosition != spot) prt.anchoredPosition = spot;

            if (_stopGo == null) return;
            var srt = (RectTransform)_stopGo.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f);
            srt.pivot = new Vector2(0f, 1f);
            srt.anchoredPosition = new Vector2(spot.x, spot.y - prt.rect.height - 4f);
        }

        private Spellbook Book()
        {
            try { return Controllers.User?.Spellbook; }
            catch { return null; }
        }

        private static int School(IQuickButton spell)
        {
            if (spell == null) return 0;
            var type = spell.GetType();
            try
            {
                System.Reflection.FieldInfo field;
                System.Reflection.PropertyInfo prop;
                if (!_schoolField.TryGetValue(type, out field))
                {
                    field = Quiet.Field(type, "schoolMagic") ?? Quiet.Field(type, "_schoolMagic");
                    _schoolField[type] = field;
                    _schoolProp[type] = field == null ? (Quiet.Property(type, "SchoolMagic") ?? Quiet.Property(type, "School")) : null;
                }
                if (field != null) return Convert.ToInt32(field.GetValue(spell));
                if (_schoolProp.TryGetValue(type, out prop) && prop != null) return Convert.ToInt32(prop.GetValue(spell, null));
                if (_schoolSaid.Add(type)) Plugin.Trace("[magic] " + type.Name + " has no visible school, book will be ordered by id");
            }
            catch (Exception e)
            {
                if (_schoolSaid.Add(type)) Plugin.Caught("[magic] school of " + type.Name + " is unreadable: " + e.Message);
            }
            return 0;
        }

        private int Grade(IQuickButton spell)
        {
            if (spell == null) return 0;
            int id = spell.Id;
            int school;
            if (Schooled.TryGetValue(id, out school)) return school;
            school = School(spell);
            Schooled[id] = school;
            return school;
        }

        private void Ranks()
        {
            string text = Plugin.CfgSpellOrder != null ? Plugin.CfgSpellOrder.Value ?? "" : "";
            if (text == _rankText) return;
            _rankText = text;
            Placed.Clear();
            foreach (var part in text.Split(','))
            {
                int id;
                if (int.TryParse(part.Trim(), out id) && id > 0 && !Placed.ContainsKey(id)) Placed[id] = Placed.Count;
            }
        }

        private int Arranged(IQuickButton a, IQuickButton b)
        {
            Ranks();
            int x, y;
            if (!Placed.TryGetValue(a.Id, out x)) x = int.MaxValue;
            if (!Placed.TryGetValue(b.Id, out y)) y = int.MaxValue;
            if (x != y) return x.CompareTo(y);
            return Order(a, b);
        }

        private int Order(IQuickButton a, IQuickButton b)
        {
            int bySchool = Grade(a).CompareTo(Grade(b));
            return bySchool != 0 ? bySchool : a.Id.CompareTo(b.Id);
        }

        private void Crown(RectTransform prt)
        {
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1f);
            prt.pivot = new Vector2(0.5f, 1f);
            var spot = new Vector2(0f, -8f);
            if (prt.anchoredPosition != spot) prt.anchoredPosition = spot;
            if (_stopGo != null && _stopGo.activeSelf) _stopGo.SetActive(false);
            if (_editGo == null) return;
            bool show = Live.Count > 0;
            if (_editGo.activeSelf != show) _editGo.SetActive(show);
            var ert = (RectTransform)_editGo.transform;
            var at = new Vector2(-prt.rect.width * 0.5f - 8f, spot.y - (Side - EditSide) * 0.5f);
            if (ert.anchoredPosition != at) ert.anchoredPosition = at;
        }

        private void EditBox(GameObject canvas)
        {
            var go = new GameObject("arrange", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(canvas.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.sizeDelta = new Vector2(EditSide, EditSide);
            var back = go.GetComponent<Image>();
            back.color = WardrobeLook.Card;
            back.sprite = OnlineWindow.Rounded(6);
            back.type = Image.Type.Sliced;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.FieldEdge;
            edge.effectDistance = new Vector2(2f, -2f);

            _editTick = new GameObject("tick", typeof(RectTransform));
            _editTick.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)_editTick.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Bar(_editTick.transform, new Vector2(-4.5f, -1.5f), 8f, -45f);
            Bar(_editTick.transform, new Vector2(2.5f, 0.5f), 14f, 50f);
            _editTick.SetActive(_arrange);

            _editNote = OnlineWindow.Label(go.transform, "", 13, FontStyle.Normal, WardrobeLook.Bright);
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
            watch.OnEnter = () => { _editHover = true; Note(); };
            watch.OnExit = () => { _editHover = false; Note(); };

            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                _arrange = !_arrange;
                if (_editTick != null) _editTick.SetActive(_arrange);
                if (!_arrange) Drop();
                if (_arrange && _armed != null) Disarm();
                if (_arrange) HideTip();
                Note();
                Plugin.Trace(_tag + " arranging " + (_arrange ? "on" : "off"));
            });
            _editGo = go;
            go.SetActive(false);
        }

        private void Note()
        {
            if (_editNote == null) return;
            string text = _arrange ? Lang.T("Перестановка включена — перетаскивай мышью")
                : _editHover ? Lang.T("Переставить заклинания") : "";
            if (_editNote.text != text) _editNote.text = text;
            _editNote.enabled = text.Length > 0;
        }

        private static void Bar(Transform host, Vector2 at, float length, float angle)
        {
            var go = new GameObject("bar", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(length, 3f);
            rt.anchoredPosition = at;
            rt.localRotation = Quaternion.Euler(0f, 0f, angle);
            var pic = go.GetComponent<Image>();
            pic.color = WardrobeLook.Accent;
            pic.raycastTarget = false;
        }

        private void Lift(int id, Sprite sprite, PointerEventData point)
        {
            if (!_arrange || _canvasGo == null) return;
            Drop();
            HideTip();
            _dragId = id;
            _ghost = new GameObject("dragged", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _ghost.transform.SetParent(_canvasGo.transform, false);
            var rt = (RectTransform)_ghost.transform;
            rt.sizeDelta = new Vector2(Side, Side);
            var pic = _ghost.GetComponent<Image>();
            pic.sprite = sprite;
            pic.preserveAspect = true;
            pic.raycastTarget = false;
            var group = _ghost.GetComponent<CanvasGroup>();
            group.alpha = 0.85f;
            group.blocksRaycasts = false;

            _gap = new GameObject("insert", typeof(RectTransform), typeof(Image));
            _gap.transform.SetParent(_canvasGo.transform, false);
            var grt = (RectTransform)_gap.transform;
            grt.sizeDelta = new Vector2(4f, Side + 6f);
            var bar = _gap.GetComponent<Image>();
            bar.color = WardrobeLook.Accent;
            bar.raycastTarget = false;
            _gap.SetActive(false);

            foreach (var pair in Spots)
            {
                if (pair.Value != id || pair.Key == null) continue;
                _liftedFade = pair.Key.GetComponent<CanvasGroup>() ?? pair.Key.gameObject.AddComponent<CanvasGroup>();
                _liftedFade.alpha = 0.3f;
                break;
            }
            Carry(point);
        }

        private List<RectTransform> Ordered()
        {
            var list = new List<RectTransform>();
            if (_cells == null) return list;
            for (int i = 0; i < _cells.childCount; i++)
            {
                var child = _cells.GetChild(i) as RectTransform;
                if (child != null && Spots.ContainsKey(child)) list.Add(child);
            }
            return list;
        }

        private void Carry(PointerEventData point)
        {
            if (_ghost == null || point == null) return;
            _ghost.transform.position = point.position;
            _gapAt = InsertAt(point.position);
            if (_gap == null) return;
            if (_gapAt < 0) { if (_gap.activeSelf) _gap.SetActive(false); return; }
            var cells = Ordered();
            float scale = _cells.lossyScale.x;
            float half = Side * 0.5f * scale;
            float space = Gap * 0.5f * scale;
            Vector3 at;
            if (_gapAt < cells.Count)
            {
                var c = cells[_gapAt].position;
                bool rowStart = _gapAt == 0 || Mathf.Abs(cells[_gapAt - 1].position.y - c.y) > half;
                at = rowStart ? new Vector3(c.x - half - space, c.y, 0f) : new Vector3((cells[_gapAt - 1].position.x + c.x) * 0.5f, c.y, 0f);
            }
            else
            {
                var c = cells[cells.Count - 1].position;
                at = new Vector3(c.x + half + space, c.y, 0f);
            }
            _gap.transform.position = at;
            if (!_gap.activeSelf) _gap.SetActive(true);
        }

        private int InsertAt(Vector2 pointer)
        {
            var cells = Ordered();
            if (cells.Count == 0) return -1;
            float scale = _cells.lossyScale.x;
            float half = Side * 0.5f * scale;
            float reach = Side * scale;
            float left = float.MaxValue, right = float.MinValue, top = float.MinValue, bottom = float.MaxValue;
            foreach (var c in cells)
            {
                left = Mathf.Min(left, c.position.x - half);
                right = Mathf.Max(right, c.position.x + half);
                top = Mathf.Max(top, c.position.y + half);
                bottom = Mathf.Min(bottom, c.position.y - half);
            }
            if (pointer.x < left - reach || pointer.x > right + reach || pointer.y > top + reach || pointer.y < bottom - reach) return -1;
            float rowY = cells[0].position.y;
            float best = float.MaxValue;
            foreach (var c in cells)
            {
                float d = Mathf.Abs(c.position.y - pointer.y);
                if (d < best) { best = d; rowY = c.position.y; }
            }
            int first = -1, last = -1;
            for (int i = 0; i < cells.Count; i++)
            {
                if (Mathf.Abs(cells[i].position.y - rowY) > half) continue;
                if (first < 0) first = i;
                last = i;
            }
            if (first < 0) return -1;
            for (int i = first; i <= last; i++)
                if (pointer.x < cells[i].position.x) return i;
            return last + 1;
        }

        private void Land(PointerEventData point)
        {
            int moved = _dragId;
            int at = point != null ? InsertAt(point.position) : -1;
            Drop();
            if (!_arrange || moved == 0 || at < 0 || _cells == null) return;
            var ids = new List<int>(Sig);
            int from = ids.IndexOf(moved);
            if (from < 0) return;
            int to = at > from ? at - 1 : at;
            if (to == from) return;
            ids.RemoveAt(from);
            ids.Insert(Mathf.Clamp(to, 0, ids.Count), moved);
            Ranks();
            var kept = new List<int>(Placed.Keys);
            kept.Sort((x, y) => Placed[x].CompareTo(Placed[y]));
            foreach (int id in kept) if (!ids.Contains(id)) ids.Add(id);
            var names = new List<string>();
            foreach (int id in ids) names.Add(id.ToString());
            if (Plugin.CfgSpellOrder != null) Plugin.CfgSpellOrder.Value = string.Join(",", names.ToArray());
            Plugin.Trace(_tag + " spell " + moved + " moved from place " + (from + 1) + " to " + (to + 1));
        }

        private void Drop()
        {
            _dragId = 0;
            _gapAt = -1;
            if (_ghost != null) UnityEngine.Object.Destroy(_ghost);
            _ghost = null;
            if (_gap != null) UnityEngine.Object.Destroy(_gap);
            _gap = null;
            if (_liftedFade != null) _liftedFade.alpha = 1f;
            _liftedFade = null;
        }

        private void Column(RectTransform prt)
        {
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f);
            prt.pivot = new Vector2(1f, 0.5f);
            var spot = new Vector2(-SideGap, 0f);
            if (prt.anchoredPosition != spot) prt.anchoredPosition = spot;
            Wheel(prt);

            if (_stopGo == null) return;
            var srt = (RectTransform)_stopGo.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(1f, 0.5f);
            srt.pivot = new Vector2(1f, 0.5f);
            srt.anchoredPosition = new Vector2(spot.x - prt.rect.width - 6f, spot.y);
        }

        private void Strip(RectTransform prt)
        {
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 0f);
            prt.pivot = new Vector2(0f, 0f);
            var grid = _panelGo.GetComponent<GridLayoutGroup>();
            float lift = grid != null ? Mathf.Max(0f, (CombatBar.SmallSide - grid.cellSize.y) * 0.5f) : 0f;
            var spot = new Vector2(CombatBar.SkillsX, CombatBar.SkillsY + lift);
            if (prt.anchoredPosition != spot) prt.anchoredPosition = spot;

            if (_stopGo == null) return;
            var srt = (RectTransform)_stopGo.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 0f);
            srt.pivot = new Vector2(0f, 0f);
            srt.anchoredPosition = new Vector2(spot.x, spot.y + prt.rect.height + 6f);
        }

        private void Wheel(RectTransform prt)
        {
            bool need = _total > Cap;
            if (!need)
            {
                if (_upGo != null && _upGo.activeSelf) _upGo.SetActive(false);
                if (_downGo != null && _downGo.activeSelf) _downGo.SetActive(false);
                return;
            }
            if (_upGo == null) _upGo = Arrow(true);
            if (_downGo == null) _downGo = Arrow(false);
            if (_upGo == null || _downGo == null) return;
            if (!_upGo.activeSelf) _upGo.SetActive(true);
            if (!_downGo.activeSelf) _downGo.SetActive(true);

            float half = prt.rect.height * 0.5f;
            var up = (RectTransform)_upGo.transform;
            up.anchorMin = up.anchorMax = new Vector2(1f, 0.5f);
            up.pivot = new Vector2(1f, 0f);
            up.anchoredPosition = new Vector2(-SideGap, half + 4f);
            var down = (RectTransform)_downGo.transform;
            down.anchorMin = down.anchorMax = new Vector2(1f, 0.5f);
            down.pivot = new Vector2(1f, 1f);
            down.anchoredPosition = new Vector2(-SideGap, -half - 4f);

            var dim = new Color(WardrobeLook.Bright.r, WardrobeLook.Bright.g, WardrobeLook.Bright.b, 0.3f);
            if (_upPic != null) _upPic.color = _page > 0 ? WardrobeLook.Bright : dim;
            if (_downPic != null) _downPic.color = _page < _total - Cap ? WardrobeLook.Bright : dim;
        }

        private GameObject Arrow(bool up)
        {
            if (_canvasGo == null) return null;
            var go = new GameObject(up ? "up" : "down", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(_canvasGo.transform, false);
            var back = go.GetComponent<Image>();
            back.color = WardrobeLook.Button;
            back.sprite = OnlineWindow.Rounded(6);
            back.type = Image.Type.Sliced;
            var edge = go.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);
            ((RectTransform)go.transform).sizeDelta = new Vector2(Side, 20f);

            var tip = new GameObject("mark", typeof(RectTransform), typeof(Image));
            tip.transform.SetParent(go.transform, false);
            var pic = tip.GetComponent<Image>();
            pic.sprite = Icons.Downward();
            pic.color = WardrobeLook.Bright;
            pic.raycastTarget = false;
            pic.preserveAspect = true;
            var trt = (RectTransform)tip.transform;
            OnlineWindow.Place(trt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(6f, 3f), new Vector2(-6f, -3f));
            if (up) trt.localRotation = Quaternion.Euler(0f, 0f, 180f);
            if (up) _upPic = pic; else _downPic = pic;

            var press = go.GetComponent<Button>();
            press.targetGraphic = back;
            var colors = press.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            press.colors = colors;
            press.onClick.AddListener(() => Scroll(up ? -1 : 1));
            return go;
        }

        private void Roll()
        {
            if (_panelGo == null || _total <= Cap) return;
            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(wheel) < 0.01f) return;
            if (!Under()) return;
            Scroll(wheel > 0f ? -1 : 1);
        }

        internal bool Under()
        {
            if (!_things || _panelGo == null || !_panelGo.activeInHierarchy) return false;
            return Hit(_panelGo) || Hit(_upGo) || Hit(_downGo);
        }

        private static bool Hit(GameObject go)
        {
            return go != null && go.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)go.transform, Input.mousePosition, null);
        }

        private void Scroll(int by)
        {
            int was = _page;
            _page = Mathf.Clamp(_page + by, 0, Mathf.Max(0, _total - Cap));
            if (_page == was) return;
            Sig.Clear();
            _pollAt = 0f;
            Plugin.Trace(_tag + " scroll: from " + (_page + 1) + " of " + _total);
        }

        private void Stop()
        {
            if (_canvasGo == null) return;
            if (_stopGo == null)
            {
                _stopGo = new GameObject("cancel", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
                _stopGo.transform.SetParent(_canvasGo.transform, false);
                var back = _stopGo.GetComponent<Image>();
                back.color = WardrobeLook.Danger;
                back.sprite = OnlineWindow.Rounded(6);
                back.type = Image.Type.Sliced;
                var edge = _stopGo.GetComponent<Outline>();
                edge.effectColor = WardrobeLook.Edge;
                edge.effectDistance = new Vector2(2f, -2f);
                var srt = (RectTransform)_stopGo.transform;
                srt.sizeDelta = new Vector2(Side, Side);
                var text = OnlineWindow.Label(_stopGo.transform, "✕", 30, FontStyle.Bold, WardrobeLook.DangerText);
                text.alignment = TextAnchor.MiddleCenter;
                text.raycastTarget = false;
                OnlineWindow.Place(text.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var stop = _stopGo.GetComponent<Button>();
                stop.targetGraphic = back;
                var colors = stop.colors;
                colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
                stop.colors = colors;
                stop.onClick.AddListener(Disarm);
            }
            bool want = _armed != null;
            if (_stopGo.activeSelf != want) _stopGo.SetActive(want);
        }

        private bool Cancel()
        {
            if (_armed == null) return false;
            Disarm();
            return true;
        }

        internal void Off()
        {
            if (_armed != null) Disarm();
            Veil(_hidden, false);
            _hidden = null;
            _found = false;
            _ctrl = null;
            _armed = null;
            _sourceAt = 0f;
            Close();
        }

        private void Source()
        {
            if (_found && Time.unscaledTime < _sourceAt) return;
            _sourceAt = Time.unscaledTime + 2f;
            try
            {
                if (_spells ? Book() == null : Holder() == null) { _found = false; return; }
                _found = true;
                if (_hidden != null || _potions) return;
                _ctrl = null;
                var button = FromController() ?? FromContainer();
                if (button == null) { Plugin.Trace(_tag + " skills button not found"); return; }
                _hidden = button.gameObject;
                Plugin.Trace(_tag + " button hidden: " + button.name);
            }
            catch (Exception e) { Plugin.Caught(_tag + " source: " + e.Message); }
        }

        private QuickButtonStateHolder Holder()
        {
            try
            {
                var data = Controllers.User;
                var manager = data?.CombatData?.ButtonManager;
                if (manager == null) return null;
                return _tricks ? manager.Dodges : _things ? manager.QuickSlots : manager.Skills;
            }
            catch { return null; }
        }
    }
}
