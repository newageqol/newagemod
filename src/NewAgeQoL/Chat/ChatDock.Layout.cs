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
        private static Canvas Sheet()
        {
            if (_canvas == null && _canvasGo != null) _canvas = _canvasGo.GetComponent<Canvas>();
            return _canvas;
        }

        private static RectTransform Layer(string name, Color color, bool edged)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_root, false);
            var art = go.GetComponent<Image>();
            art.color = color;
            art.sprite = Ui.Rounded(16);
            art.type = Image.Type.Sliced;
            art.raycastTarget = edged;
            if (edged)
            {
                var edge = go.AddComponent<Outline>();
                edge.effectColor = Theme.Edge;
                edge.effectDistance = new Vector2(1f, -1f);
            }
            return (RectTransform)go.transform;
        }

        private static void Hat(float rise, float tabWide)
        {
            if (_sheet == null) return;
            var top = new Vector2(0f, rise);
            if (_sheet.offsetMax != top) _sheet.offsetMax = top;
            bool shown = rise > 0f && tabWide > 0f;
            Cap(_hat, shown, rise, tabWide, 0f);
            Cap(_hatRim, shown, rise, tabWide, 1f);
            Wing(_wingL, rise, EffectColumn.Mine.Plate, true, 0f);
            Wing(_wingLRim, rise, EffectColumn.Mine.Plate, true, 1f);
            Wing(_wingR, rise, EffectColumn.Picked.Plate, false, 0f);
            Wing(_wingRRim, rise, EffectColumn.Picked.Plate, false, 1f);
        }

        private static void Wing(RectTransform rt, float rise, float wide, bool left, float rim)
        {
            if (rt == null) return;
            bool shown = rise > 0f && wide > 0f;
            if (rt.gameObject.activeSelf != shown) rt.gameObject.SetActive(shown);
            if (!shown) return;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(left ? 1f : 0f, 0f);
            var size = new Vector2(wide + rim * 2f, CombatBar.TabHigh + TabCurve + rim);
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            float x = EffectColumn.Near - rim;
            var spot = new Vector2(left ? -x : x, rise - TabCurve);
            if (rt.anchoredPosition != spot) rt.anchoredPosition = spot;
        }

        private static void Cap(RectTransform rt, bool shown, float rise, float wide, float rim)
        {
            if (rt == null) return;
            if (rt.gameObject.activeSelf != shown) rt.gameObject.SetActive(shown);
            if (!shown) return;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            float tall = CombatBar.TabHigh + TabCurve + rim;
            var size = new Vector2(wide + rim * 2f, tall);
            if (rt.sizeDelta != size) rt.sizeDelta = size;
            var spot = new Vector2(0f, rise - TabCurve);
            if (rt.anchoredPosition != spot) rt.anchoredPosition = spot;
        }

        private static void Place(bool deep)
        {
            float scale = Scale(Sheet());
            float high = Fits(Want + CombatBar.Spare);
            var area = _canvasGo != null ? _canvasGo.transform as RectTransform : null;
            float room = area != null && area.rect.width > 100f ? area.rect.width - Edge * 2f : Wide;
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0f);
            _root.pivot = new Vector2(0.5f, 0f);
            var size = new Vector2(Mathf.Min(Mathf.Max(Wide, CombatBar.Need), room), high + Sink);
            if (_root.sizeDelta != size) _root.sizeDelta = size;
            var spot = new Vector2(0f, Edge - Sink);
            if (_root.anchoredPosition != spot) _root.anchoredPosition = spot;
            Hat(CombatBar.Row, CombatBar.TabWide);
            Lift((high + Edge + CombatBar.Height + SpeedBar.Height) * scale, deep);
        }

        private static void Paint()
        {
            Ink();
            Clock();
            Count();
            Cap();
            Level();
            if (GameState.InCombat() && Fight()) return;
            _glideOf = null;
            if (Rest.Holds(Time.unscaledTime))
            {
                for (int row = 0; row < FightRest.Rows; row++) Value(row, Rest.Now(row), Rest.Top(row), true);
                return;
            }
            var ind = Ind();
            if (ind == null) return;
            Value(0, ind.CurrentLife, ind.MaxLife, true);
            Value(1, ind.CurrentMana, ind.MaxMana, true);
            Value(2, ind.CurrentStamina, ind.MaxStamina, true);
            Value(3, ind.CurrentExpower, Mathf.Max(ind.MaxExpower, ind.CurrentExpower), true);
        }

        private static void Clock()
        {
            if (_clock == null) return;
            var at = Server();
            string now = at.HasValue ? Kyiv.From(at.Value).ToString("HH:mm") : "--:--";
            string place = (_clock.gameObject.activeInHierarchy ? "visible" : "hidden")
                + ", position " + _clock.rectTransform.anchoredPosition + " size " + _clock.rectTransform.sizeDelta;
            if (place != _clockPlace)
            {
                _clockPlace = place;
                Journal.Trace("[dock] clock: " + now + ", label " + place);
            }
            if (at.HasValue && !_clockOk)
            {
                _clockOk = true;
                Journal.Log?.LogInfo("[dock] server time received: " + at.Value.ToString("yyyy-MM-dd HH:mm:ss") + " UTC");
            }
            if (now == _shown) return;
            _shown = now;
            _clock.text = now;
        }

        private static void Once(string why)
        {
            if (why == _said) return;
            _said = why;
            Journal.Trace("[dock] server time: " + why);
        }

        private static DateTime? Server()
        {
            try
            {
                var time = DependencyContainer.GetContainer()?.Resolve<GameTime>();
                if (time == null) { Once("game clock not found"); return null; }
                if (time.GetDifference() == 0L) { Once("server offset not received yet"); return null; }
                return time.CurrentServerUTCTime;
            }
            catch (Exception e) { Journal.Caught("[dock] server time: " + e.Message); return null; }
        }

        internal static float CoverPixels
        {
            get
            {
                if (_canvasGo == null || !Active) return 0f;
                return (PanelHeight + CombatBar.Height) * Scale(Sheet());
            }
        }

        private static bool Fight()
        {
            try
            {
                var cd = GameState.Combat();
                var me = cd != null ? cd.MyCharacter : null;
                var ind = me != null ? me.Indicators : null;
                if (ind == null) return false;
                var later = Outcome.Of(cd, me.UserId);
                bool fallen = ind.IsDead || cd.GetCharacter(me.UserId) == null;
                if (fallen != _fallen)
                {
                    _fallen = fallen;
                    if (fallen) Journal.Trace("[dock] own fighter is dead or removed from the field, life " + ind.CurrentLife + " ignored");
                }
                int life = ind.CurrentLife + later.Life;
                if (fallen && life > 0) life = 0;
                bool jump = Another(ind);
                Own(0, life, ind.MaxLife, jump);
                Own(1, ind.CurrentMana + later.Mana, ind.MaxMana, jump);
                Own(2, ind.CurrentStamina + later.Stamina, ind.MaxStamina, jump);
                var whole = Ind();
                int top = whole != null ? whole.MaxExpower : 0;
                if (top <= 0) top = ind.MaxExpower;
                int expower = ind.CurrentExpower + later.Expower;
                Own(3, expower, Mathf.Max(top, expower), jump);
                Rest.Stay(Time.unscaledTime);
                return true;
            }
            catch (Exception e) { Journal.Caught("[dock] combat indicators: " + e.Message); return false; }
        }

        private static void Cap()
        {
            var mark = Marks[3];
            if (mark == null) return;
            var cap = Flasks.Exact(ShroomFace);
            if (cap != null && cap.texture != null)
            {
                if (mark.sprite == cap) return;
                mark.sprite = cap;
                mark.color = Color.white;
                return;
            }
            if (mark.sprite != null && mark.sprite.texture != null) return;
            var own = Icons.Mushroom();
            if (own == null) return;
            mark.sprite = own;
            mark.color = Paints[3];
        }

        private static void Level()
        {
            if (_levelRow == null) return;
            var info = Whose();
            bool show = info != null && info.NextLevelExperience > 0L && !GameState.InCombat();
            if (_levelRow.activeSelf != show)
            {
                _levelRow.SetActive(show);
                if (!show && _levelTip) { _levelTip = false; HideTip(); }
            }
            if (!show) return;
            Value(4, info.Experience, info.NextLevelExperience, true);
            if (!_levelTip) return;
            string tip = Left();
            if (tip == _levelSaid) return;
            _levelSaid = tip;
            ShowTip(_levelBar, tip);
        }

        private static string Left()
        {
            var info = Whose();
            if (info == null) return "";
            long left = info.NextLevelExperience - info.Experience;
            return Lang.F("До уровня: {0}", Split(left > 0L ? left : 0L));
        }

        private static string Split(long value)
        {
            bool minus = value < 0L;
            string digits = (minus ? -value : value).ToString();
            var made = new StringBuilder(digits.Length + digits.Length / 3 + 1);
            if (minus) made.Append('-');
            int head = digits.Length % 3;
            if (head == 0) head = 3;
            made.Append(digits, 0, head);
            for (int at = head; at < digits.Length; at += 3) made.Append(' ').Append(digits, at, 3);
            return made.ToString();
        }

        private static void Fit(Text text, float room)
        {
            room -= 6f;
            if (room <= 8f) return;
            if (text.fontSize != BarFont) text.fontSize = BarFont;
            float want = text.preferredWidth;
            if (want <= room) return;
            int size = Mathf.Clamp(Mathf.FloorToInt(BarFont * room / want), BarLeast, BarFont);
            text.fontSize = size;
            while (size > BarLeast && text.preferredWidth > room) { size--; text.fontSize = size; }
        }

        private static GeneralUserInfo Whose()
        {
            try { return Controllers.User?.UserInfo; }
            catch { return null; }
        }

        private static void Value(int row, long now, long top, bool jump)
        {
            var text = Values[row];
            if (text == null || Fills[row] == null) return;
            Glides[row].Aim(now, top, jump);
            string line = Split(now) + " / " + Split(top);
            if (text.text != line) text.text = line;
            float room = text.rectTransform.rect.width;
            if (Fitted[row] == line && Mathf.Abs(FitRoom[row] - room) < 1f) return;
            Fitted[row] = line;
            FitRoom[row] = room;
            Fit(text, room);
        }

        private static UserIndicators Ind()
        {
            try { return Controllers.User?.Indicators; }
            catch { return null; }
        }

        private static float Scale(Canvas canvas)
        {
            return canvas != null && canvas.scaleFactor > 0.01f ? canvas.scaleFactor : 1f;
        }

        private static float Fits(float want)
        {
            var area = _canvasGo != null ? _canvasGo.transform as RectTransform : null;
            if (area == null || area.rect.height < 100f) return want;
            return Mathf.Min(want, area.rect.height - 120f);
        }

        private static void Lift(float pixels, bool deep)
        {
            bool want = pixels > 1f;
            foreach (var path in Paths)
            {
                Raise raise;
                if (!Raises.TryGetValue(path, out raise)) { raise = new Raise(); Raises[path] = raise; }

                if (raise.Rt == null && !ReferenceEquals(raise.Rt, null)) { raise.Rt = null; raise.Look = 0f; }
                RectTransform rt = raise.Rt;
                if (Time.unscaledTime >= raise.Look)
                {
                    try
                    {
                        var go = GameObject.Find(path);
                        if (go != null) rt = go.transform as RectTransform;
                    }
                    catch (System.Exception slip) { Journal.Slip("[ChatDock.Layout]", slip); }
                    raise.Look = Time.unscaledTime + (rt != null ? 2f : GameState.SceneFresh ? 0.1f : 0.5f);
                }
                if (rt == null) rt = raise.Rt;
                if (rt == null) continue;
                if (raise.Rt != rt)
                {
                    raise.Rt = rt;
                    raise.Home = rt.anchoredPosition;
                    raise.Size = rt.localScale;
                    raise.Up = false;
                }

                bool low = path.EndsWith("BottomPanel", StringComparison.Ordinal);
                if (!want)
                {
                    if (raise.Up)
                    {
                        rt.anchoredPosition = raise.Home;
                        if (deep && low) Grow(rt);
                        if (low) { Uncorner(); Uncenter(); }
                        raise.Up = false;
                    }
                    continue;
                }
                float scale = Scale(rt.GetComponentInParent<Canvas>());
                if (low) Trim(rt);
                var target = raise.Home + new Vector2(0f, pixels / scale);
                if ((rt.anchoredPosition - target).sqrMagnitude > 0.25f) rt.anchoredPosition = target;
                raise.Up = true;
                if (deep && low) { Corner(rt, scale); Center(rt, scale); }
            }
        }
    }
}
