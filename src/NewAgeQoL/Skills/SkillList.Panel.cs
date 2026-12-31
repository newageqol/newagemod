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
        private List<IQuickButton> All()
        {
            return All(new List<IQuickButton>());
        }

        private List<IQuickButton> All(List<IQuickButton> into)
        {
            into.Clear();
            Seen.Clear();
            if (_spells)
            {
                var book = Book();
                if (book == null) return into;
                foreach (var round in Rounds)
                {
                    var part = book.GetButtonsByRoundType(round);
                    if (part == null) continue;
                    foreach (var one in part)
                        if (one != null && Seen.Add(one.Id)) into.Add(one);
                }
                if (_order == null) _order = Arranged;
                into.Sort(_order);
                return into;
            }
            var holder = Holder();
            if (holder == null) return into;
            foreach (var round in Rounds)
            {
                var part = holder.GetButtonsByRoundType(round);
                if (part == null) continue;
                foreach (var one in part)
                    if (one != null && Seen.Add(one.Id)) into.Add(one);
            }
            if (!_things) return into;
            for (int i = into.Count - 1; i >= 0; i--)
                if ((Shelf(into[i].Id) >= 0) != _potions) into.RemoveAt(i);
            if (_potions) into.Sort(ByShelf);
            return into;
        }

        private string Key => _tricks ? "DodgesButton" : _things ? "UsedThingsButton" : _spells ? "SpellsButton" : "MasteriesButton";

        private Component FromController()
        {
            try
            {
                var ctrl = Controllers.Get<CombatButtonsController>();
                if (ctrl == null) return null;
                _ctrl = ctrl;
                return AccessTools.Property(typeof(CombatButtonsController), Key)?.GetValue(ctrl) as Component;
            }
            catch (Exception e) { Journal.Caught(_tag + " combat controller: " + e.Message); return null; }
        }

        private Component FromContainer()
        {
            try
            {
                var box = DependencyContainer.GetContainer();
                if (box == null) return null;
                if (_spells) return box.Resolve<ComplexSectorButtonSelector>(Key);
                return box.Resolve<SimpleSectorButtonSelector>(Key);
            }
            catch (Exception e) { Journal.Caught(_tag + " button " + Key + " from container: " + e.Message); return null; }
        }

        internal static void Veil(GameObject go, bool hide)
        {
            if (go == null) return;
            var veil = go.GetComponent<CanvasGroup>();
            if (veil != null) { veil.alpha = 1f; veil.blocksRaycasts = true; veil.interactable = true; }
            if (go.activeSelf == !hide) return;
            go.SetActive(!hide);
            var parent = go.transform.parent as RectTransform;
            if (parent != null) LayoutRebuilder.MarkLayoutForRebuild(parent);
        }

        private void Close()
        {
            _tipGo = null;
            _tipText = null;
            _tipFor = 0;
            _stopGo = null;
            _upGo = null;
            _downGo = null;
            _upPic = null;
            _downPic = null;
            Drop();
            _editGo = null;
            _editTick = null;
            _editNote = null;
            _editHover = false;
            _foldGo = null;
            _foldMark = null;
            _foldHover = false;
            _arrange = false;
            Spots.Clear();
            Live.Clear();
            Marks.Clear();
            if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            _canvasGo = null;
            _panelGo = null;
            _cells = null;
            Sig.Clear();
            Schooled.Clear();
        }

        private void Build()
        {
            Close();
            var go = new GameObject(_tricks ? "QoLTrickRow" : _things ? "QoLThingColumn" : _spells ? "QoLSpellRow" : "QoLSkillList", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo = go;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 280;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            UiScale.Own(scaler);

            if (_potions)
            {
                _panelGo = new GameObject("shelves", typeof(RectTransform), typeof(Image));
                _panelGo.transform.SetParent(go.transform, false);
                var back = _panelGo.GetComponent<Image>();
                back.color = Theme.Window;
                back.sprite = Ui.Rounded(16);
                back.type = Image.Type.Sliced;
                Theme.Frame(_panelGo, Theme.Edge);
                var srt = (RectTransform)_panelGo.transform;
                srt.anchorMin = srt.anchorMax = Vector2.zero;
                srt.pivot = Vector2.zero;
                _panelGo.SetActive(false);
                _cells = _panelGo.transform;
                return;
            }

            _panelGo = new GameObject("skills", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            _panelGo.transform.SetParent(go.transform, false);
            var prt = (RectTransform)_panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 1f);
            prt.pivot = new Vector2(1f, 1f);
            prt.anchoredPosition = new Vector2(-SideGap, -TopGap);

            var grid = _panelGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(Side, Side);
            grid.spacing = new Vector2(Gap, Gap);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Columns;

            var fit = _panelGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _cells = _panelGo.transform;
            if (!_spells) return;
            EditBox(go);
            FoldBox(go);
        }

        private void Repaint()
        {
            try { if (_cells != null) Paint(Shown()); }
            catch (Exception e) { Journal.Caught(_tag + " redraw: " + e.Message); }
        }

        private List<IQuickButton> Shown()
        {
            var all = All(Bag);
            if (_potions) return all;
            if (_things)
            {
                _total = all.Count;
                if (_total <= Cap) { _page = 0; return all; }
                _page = Mathf.Clamp(_page, 0, _total - Cap);
                Sheet.Clear();
                for (int i = 0; i < Cap; i++) Sheet.Add(all[_page + i]);
                return Sheet;
            }
            if (!_tricks) return all;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var one = all[i];
                if (one == null) continue;
                if (one.Id == DodgesButtonStateHolder.HantingOnButtonId || one.Id == DodgesButtonStateHolder.HantingOffButtonId)
                    all.RemoveAt(i);
            }
            all.Sort(Arrived);
            return all;
        }

        internal static void Came(QuickButton button, EQuickButtonType type)
        {
            if (button == null || type != EQuickButtonType.DODGE) return;
            Arrival[button.Id] = ++_arrivals;
        }

        private static int Rank(IQuickButton one)
        {
            int at;
            return one != null && Arrival.TryGetValue(one.Id, out at) ? at : int.MaxValue;
        }

        private static int Arrived(IQuickButton a, IQuickButton b)
        {
            int byArrival = Rank(a).CompareTo(Rank(b));
            return byArrival != 0 ? byArrival : a.Id.CompareTo(b.Id);
        }

        private void Refresh()
        {
            if (_cells == null) return;
            var all = Shown();
            if (!Same(all))
            {
                Sig.Clear();
                for (int i = 0; i < all.Count; i++) Sig.Add(all[i].Id);
                Rebuild(all);
            }
            Paint(all);
        }

        private bool Same(List<IQuickButton> all)
        {
            if (Sig.Count != all.Count) return false;
            for (int i = 0; i < Sig.Count; i++)
                if (Sig[i] != all[i].Id) return false;
            return true;
        }

        private void Rebuild(List<IQuickButton> all)
        {
            HideTip();
            for (int i = _cells.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_cells.GetChild(i).gameObject);
            if (_potions) Glass.Under(_panelGo, 16f);
            Drop();
            Spots.Clear();
            Live.Clear();
            Marks.Clear();
            foreach (var one in all) Slot(one);
            if (!_potions) return;
            foreach (var one in all)
            {
                int shelf = Shelf(one.Id);
                if (shelf < 0 || Marks.ContainsKey(shelf)) continue;
                var markGo = new GameObject("shelf" + shelf, typeof(RectTransform), typeof(Image));
                markGo.transform.SetParent(_cells, false);
                var mark = markGo.GetComponent<Image>();
                mark.sprite = ShelfMark(shelf);
                mark.color = ShelfPaints[shelf];
                mark.preserveAspect = true;
                mark.raycastTarget = false;
                var mrt = (RectTransform)markGo.transform;
                mrt.anchorMin = mrt.anchorMax = Vector2.zero;
                mrt.pivot = new Vector2(0.5f, 0.5f);
                Marks[shelf] = mark;
            }
            _dockSide = 0f;
        }

        private void Dock(RectTransform prt)
        {
            bool any = Sig.Count > 0 && ChatDock.Active;
            if (prt.gameObject.activeSelf != any) prt.gameObject.SetActive(any);
            if (!any) return;

            var canvas = _canvasGo.GetComponent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
            float grow = Mathf.Clamp(Options.PotionScale.Value, 0.7f, 1.6f);
            float biggest = DockBiggest * grow, smallest = DockSmallest * grow;
            float room = ChatDock.LeftPixels / scale - DockGap * 2f;
            float high = Mathf.Max(biggest * 2f, ChatDock.PanelPixels / scale * Mathf.Max(1f, grow));

            Array.Clear(ShelfCount, 0, ShelfCount.Length);
            foreach (int id in Sig)
            {
                int shelf = Shelf(id);
                if (shelf >= 0) ShelfCount[shelf]++;
            }
            int rows = 0, widest = 0;
            foreach (int n in ShelfCount)
            {
                if (n == 0) continue;
                rows++;
                if (n > widest) widest = n;
            }
            if (rows == 0 || room < DockPad * 2f + Mathf.Round(smallest * 0.6f) + smallest + ShelfGap) { prt.gameObject.SetActive(false); return; }

            float side = biggest, mark = 0f;
            int per = 1, lines = rows;
            for (; side >= smallest; side--)
            {
                mark = Mathf.Round(side * 0.6f);
                per = Mathf.FloorToInt((room - DockPad * 2f - mark) / (side + ShelfGap));
                if (per < 1) continue;
                lines = 0;
                foreach (int n in ShelfCount) if (n > 0) lines += (n + per - 1) / per;
                if (lines * side + (lines - 1) * ShelfGap + DockPad * 2f <= high) break;
            }
            side = Mathf.Max(smallest, side);
            int across = Mathf.Min(widest, per);
            float sunk = ChatDock.SinkPixels / scale;
            var size = new Vector2(DockPad * 2f + mark + across * (side + ShelfGap), DockPad * 2f + lines * side + (lines - 1) * ShelfGap + sunk);
            if (prt.sizeDelta != size) prt.sizeDelta = size;
            var corner = new Vector2(1f, 0f);
            if (prt.anchorMin != corner) prt.anchorMin = prt.anchorMax = corner;
            if (prt.pivot != Vector2.zero) prt.pivot = Vector2.zero;
            var spot = new Vector2(Mathf.Min(-DockGap - size.x, DockGap - ChatDock.LeftPixels / scale), -sunk);
            if ((prt.anchoredPosition - spot).sqrMagnitude > 0.25f) prt.anchoredPosition = spot;
            if (side == _dockSide && size == _dockSize) return;
            _dockSide = side;
            _dockSize = size;

            int row = -1, last = -1, column = 0;
            foreach (int id in Sig)
            {
                int shelf = Shelf(id);
                if (shelf < 0) continue;
                if (shelf != last) { row++; last = shelf; column = 0; }
                else if (column > 0 && column % per == 0) row++;
                float y = size.y - DockPad - side * 0.5f - row * (side + ShelfGap);
                Image sign;
                if (column == 0 && Marks.TryGetValue(shelf, out sign) && sign != null)
                {
                    var mrt = sign.rectTransform;
                    mrt.sizeDelta = new Vector2(mark, mark);
                    mrt.anchoredPosition = new Vector2(DockPad + mark * 0.5f, y);
                }
                Cell cell;
                if (Live.TryGetValue(id, out cell) && cell.Press != null)
                {
                    var crt = (RectTransform)cell.Press.transform;
                    crt.anchorMin = crt.anchorMax = Vector2.zero;
                    crt.pivot = new Vector2(0.5f, 0.5f);
                    crt.sizeDelta = new Vector2(side, side);
                    crt.anchoredPosition = new Vector2(DockPad + mark + ShelfGap + (column % per) * (side + ShelfGap) + side * 0.5f, y);
                }
                column++;
            }
        }

        private void Paint(List<IQuickButton> all)
        {
            int sway = _spells ? Sway(OnMe()) : 0;
            foreach (var skill in all)
            {
                Cell cell;
                if (!Live.TryGetValue(skill.Id, out cell)) continue;
                string why = Why(skill);
                bool ready = why == null;
                bool poor = Native && why == Poor;
                bool bright = Soft(why);
                bool cooling = Cooling(skill);
                int rounds = skill.Recharge - skill.Turn;
                cell.Block = why;
                if (cell.Icon != null) cell.Icon.color = bright ? Color.white : cooling ? new Color(1f, 1f, 1f, 0.75f) : _potions ? new Color(0.8f, 0.8f, 0.8f, 0.7f) : new Color(0.5f, 0.5f, 0.5f, 0.4f);
                if (cell.Dim != null) cell.Dim.enabled = !bright && !cooling && !_potions;
                if (cell.Cool != null)
                {
                    cell.Cool.enabled = cooling;
                    if (cooling) cell.Cool.fillAmount = Mathf.Clamp01(1f - (float)skill.Turn / skill.Recharge);
                }
                if (cell.Left != null)
                {
                    bool show = cooling && rounds > 0 && rounds < 100 && !Summon(skill);
                    cell.Left.enabled = show;
                    if (show) cell.Left.text = Num(rounds);
                }
                if (_spells) Odds(cell, skill, sway, bright);
                else if (cell.Count != null)
                {
                    bool show = skill.Count > 0 && (skill.Count < 100 || _things);
                    cell.Count.enabled = show;
                    if (show)
                    {
                        cell.Count.text = Num(skill.Count);
                        int size = _potions && _dockSide > 0f ? Mathf.Clamp(Mathf.RoundToInt(_dockSide * 0.3f), 10, 20) : 13;
                        if (skill.Count >= 1000) size -= 2;
                        if (cell.Count.fontSize != size) cell.Count.fontSize = size;
                    }
                }
                if (cell.Edge != null)
                {
                    var edge = _arrange ? Theme.Accent : bright ? Theme.FieldEdge : new Color(Theme.Edge.r, Theme.Edge.g, Theme.Edge.b, 0.7f);
                    if (cell.Edge.effectColor != edge) cell.Edge.effectColor = edge;
                }
                if (cell.Lit != null)
                {
                    bool lit = Focus.Lit(skill);
                    if (cell.Lit.gameObject.activeSelf != lit) cell.Lit.gameObject.SetActive(lit);
                }
                if (cell.Press != null) cell.Press.interactable = ready || poor;
                if (!bright && _armed != null && _armed.Id == skill.Id) Disarm();
            }
        }

        private static string[] Numbers()
        {
            var made = new string[100];
            for (int i = 0; i < made.Length; i++) made[i] = i.ToString();
            return made;
        }

        private static string Num(int value)
        {
            return value >= 0 && value < Digits.Length ? Digits[value] : value.ToString();
        }

        private bool Cooling(IQuickButton skill)
        {
            return !skill.CanActivate && skill.Recharge > 0 && skill.Turn < skill.Recharge;
        }
    }
}
