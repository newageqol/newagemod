using System;
using System.Collections.Generic;
using System.Text;
using Transport.Messages.Common.List;
using Transport.Messages.Responses.Combat;
using Transport.Messages.Responses.Combat.States;
using Transport.Messages.Responses.User.Info;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class FighterHint
    {
        private static void Fill(AbstractCharacter ch, ICombatData cd)
        {
            bool me = cd.MyCharacter != null && cd.MyCharacter.UserId == ch.UserId;
            bool friend = me || (!ch.IsBot && cd.MyCharacter != null && ch.Team == cd.MyCharacter.Team);
            _title.text = (ch.Login ?? "?") + (me ? Lang.T("  (ты)") : "");
            _range.text = Steps(ch, cd, me);
            _range.gameObject.SetActive(_range.text.Length > 0);
            var meta = Meta;
            meta.Length = 0;
            if (ch.Level > 0) meta.Append(Lang.T("Уровень: ")).Append(ch.Level);
            if (ch.Rank > 0) meta.Append(meta.Length > 0 ? "      " : "").Append(Lang.T("Рейтинг: ")).Append(ch.Rank);
            _meta.text = meta.ToString();
            _meta.gameObject.SetActive(meta.Length > 0);
            _branch.text = ch.UserId > 0 && !me ? Branches.Text(ch.UserId) : "";
            _branch.gameObject.SetActive(_branch.text.Length > 0);

            var ind = ch.Indicators;
            if (ind != null)
            {
                var later = Outcome.Of(cd, ch.UserId);
                int life = ind.CurrentLife + later.Life;
                int mana = ind.CurrentMana + later.Mana;
                int expower = ind.CurrentExpower + later.Expower;
                _hp.text = life + " / " + ind.MaxLife;
                _mp.text = mana + " / " + ind.MaxMana;
                _sp.text = friend ? ind.CurrentStamina + later.Stamina + " / " + ind.MaxStamina : "";
                _sp.transform.parent.gameObject.SetActive(friend);
                Snug(_hp);
                Snug(_mp);
                Snug(_sp);
                _barsGo.SetActive(true);
                if (Plugin.CfgVerbose != null && Plugin.CfgVerbose.Value)
                {
                    int stamina = friend ? ind.CurrentStamina + later.Stamina : 0;
                    if (_watchId != ch.UserId || _watchLife != life || _watchMana != mana
                        || _watchStamina != stamina || _watchPower != expower || _watchQueue != later.Life
                        || _watchFriend != friend)
                    {
                        _watchId = ch.UserId;
                        _watchLife = life;
                        _watchMana = mana;
                        _watchStamina = stamina;
                        _watchPower = expower;
                        _watchQueue = later.Life;
                        _watchFriend = friend;
                        Plugin.Trace("[fighter] stats " + ch.UserId + ": life " + life + "/" + ind.MaxLife
                            + ", mana " + mana + "/" + ind.MaxMana
                            + (friend ? ", energy " + stamina + "/" + ind.MaxStamina : "")
                            + ", charges " + expower + "/" + ind.MaxExpower
                            + (later.Life != 0 ? ", of which life " + later.Life + " still in the animation queue" : ""));
                    }
                }
            }
            else _barsGo.SetActive(false);
            ShowDrinks(ch.UserId);

            List<UserEnchantmentsResponseItem> items;
            bool known = Effects(ch.UserId, out items);
            var sig = Sig;
            sig.Length = 0;
            sig.Append(ch.UserId).Append('|').Append(NamesVersion).Append('|');
            if (known)
                foreach (var it in items)
                {
                    sig.Append(it.StateType).Append(':').Append(it.StateId).Append(':').Append(it.Duration).Append(':').Append(it.Highlighting).Append(':').Append(Power(it)).Append(':');
                    if (it.Sources != null) foreach (var s in it.Sources) sig.Append(s.SourceUserId).Append('/');
                    sig.Append(';');
                }
            else sig.Append(Silent(ch.UserId) ? "?!" : "?");
            string s2 = sig.ToString();
            if (s2 != _rowsSig)
            {
                _rowsSig = s2;
                Table(ch, cd, known, items);
            }
            Width();
        }

        internal static PlayerCharacter Body(ICombatData cd)
        {
            var me = cd != null ? cd.MyCharacter : null;
            if (me == null || cd.Characters == null) return null;
            return cd.Characters.TryGetValue(me.UserId, out var mine) && ReferenceEquals(mine, me) ? me : null;
        }

        internal static int Far(AbstractCharacter ch, ICombatData cd)
        {
            var mine = Body(cd);
            if (mine == null) return -1;
            try { return HexUtils.range(mine.HexGridPosition, ch.HexGridPosition); }
            catch (Exception e) { Plugin.Caught("[fighter] distance: " + e.Message); return -1; }
        }

        internal static string Steps(AbstractCharacter ch, ICombatData cd, bool me)
        {
            if (me) return Lang.T("это ты");
            int far = Far(ch, cd);
            if (far < 0) return "";
            return Lang.F("До цели: {0} {1}", far, Cells(far));
        }

        private static string Cells(int count)
        {
            int tail = count % 100;
            if (tail >= 11 && tail <= 14) return Lang.T("клеток");
            switch (count % 10)
            {
                case 1: return Lang.T("клетка");
                case 2:
                case 3:
                case 4: return Lang.T("клетки");
                default: return Lang.T("клеток");
            }
        }

        private static void Table(AbstractCharacter ch, ICombatData cd, bool known, List<UserEnchantmentsResponseItem> items)
        {
            for (int i = _rows.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_rows.GetChild(i).gameObject);
            _rowIndex = 0;

            var list = new List<string[]>();
            var tint = new List<Color32>();
            bool head = known && items.Count > 0;
            if (head)
            {
                var body = new List<string[]>();
                var paint = new List<Color32>();
                foreach (var it in Ordered(items))
                {
                    string name = StateName(it);
                    int power = Power(it);
                    string dur = it.Duration > 1000 ? Lang.T("до конца боя") : it.Duration > 0 ? it.Duration + " " + Turns(it.Duration) : "";
                    body.Add(new[] { name, Sources(it, cd, ch.UserId), power != 0 ? power.ToString() : "", dur });
                    paint.Add(it.Highlighting == (int)EHighlightingType.Positive ? WardrobeLook.Good
                            : it.Highlighting == (int)EHighlightingType.Negative ? WardrobeLook.Bad
                            : WardrobeLook.Body);
                }
                var cap = new[] { Lang.T("Название"), Lang.T("Источник"), Lang.T("Эффект"), Lang.T("Длительность") };
                bool extra = false;
                for (int c = 1; c < 4; c++)
                {
                    bool any = false;
                    foreach (var row in body) if (row[c].Length > 0) { any = true; break; }
                    if (any) extra = true; else cap[c] = "";
                }
                head = extra;
                if (head)
                {
                    list.Add(cap);
                    tint.Add(WardrobeLook.Label);
                }
                list.AddRange(body);
                tint.AddRange(paint);
            }
            else
            {
                list.Add(new[] { Status(ch, cd, known), "", "", "" });
                tint.Add(WardrobeLook.Body);
            }

            var wide = new float[4];
            for (int i = 0; i < list.Count; i++)
            {
                var style = head && i == 0 ? FontStyle.Bold : FontStyle.Normal;
                list[i][0] = Clip(list[i][0], NameMax, style);
                list[i][1] = Clip(list[i][1], SrcMax, style);
                for (int c = 0; c < 4; c++) wide[c] = Mathf.Max(wide[c], Measure(list[i][c], CellFont, style));
            }
            float total = 0f;
            int shown = 0;
            for (int c = 0; c < 4; c++)
            {
                if (wide[c] <= 0f) continue;
                wide[c] = Mathf.Ceil(wide[c]) + 2f;
                total += wide[c];
                shown++;
            }
            if (shown > 1) total += Gap * (shown - 1);
            _tableW = total + 8f;

            for (int i = 0; i < list.Count; i++)
            {
                AddRow(list[i], wide, tint[i], head && i == 0);
                if (head && i == 0) Rule(_rows);
            }
        }

        internal static string Status(AbstractCharacter ch, ICombatData cd, bool known)
        {
            if (known) return Lang.T("нет эффектов");
            return Silent(ch.UserId) ? Lang.T("нет эффектов") : Lang.T("загружаю…");
        }

        private static void AddRow(string[] cells, float[] wide, Color32 color, bool head)
        {
            var go = new GameObject("row", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(_rows, false);
            var bg = go.GetComponent<Image>();
            bg.raycastTarget = false;
            bool stripe = !head && (_rowIndex++ & 1) == 0;
            bg.color = stripe ? new Color(1f, 1f, 1f, 0.05f) : new Color(1f, 1f, 1f, 0f);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(3, 3, 0, 0);
            h.spacing = Gap;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            var style = head ? FontStyle.Bold : FontStyle.Normal;
            for (int c = 0; c < 4; c++)
            {
                if (wide[c] <= 0f) continue;
                Cell(go.transform, cells[c], wide[c], style, color);
            }
        }

        private static void Cell(Transform row, string text, float width, FontStyle style, Color32 color)
        {
            var t = Line(row, CellFont, style, color, TextAnchor.MiddleLeft);
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width; le.preferredHeight = 13f; le.minHeight = 13f;
        }

        private static float Measure(string text, int size, FontStyle style, bool rich = false)
        {
            if (_measure == null || string.IsNullOrEmpty(text)) return 0f;
            _measure.fontSize = size;
            _measure.fontStyle = style;
            _measure.supportRichText = rich;
            _measure.text = text;
            return _measure.preferredWidth;
        }

        private static string Clip(string text, float max, FontStyle style)
        {
            if (string.IsNullOrEmpty(text) || Measure(text, CellFont, style) <= max) return text;
            string best = "…";
            int low = 1, high = text.Length - 1;
            while (low <= high)
            {
                int mid = low + (high - low) / 2;
                string cut = text.Substring(0, mid).TrimEnd() + "…";
                if (Measure(cut, CellFont, style) <= max) { best = cut; low = mid + 1; }
                else high = mid - 1;
            }
            return best;
        }

        internal static void Width()
        {
            if (_board == null || _ble == null) return;
            float w = _tableW;
            w = Mathf.Max(w, Measure(_title.text, 12, FontStyle.Bold));
            if (_range.gameObject.activeSelf) w = Mathf.Max(w, Measure(_range.text, 12, FontStyle.Bold));
            if (_meta.gameObject.activeSelf) w = Mathf.Max(w, Measure(_meta.text, 9, FontStyle.Normal));
            if (_branch.gameObject.activeSelf) w = Mathf.Max(w, Measure(_branch.text, 9, FontStyle.Normal));
            if (_barsGo != null && _barsGo.activeSelf)
            {
                float bars = Wide(_hp) + 1f + 13f + 8f + Wide(_mp) + 1f + 13f;
                if (_sp.transform.parent.gameObject.activeSelf) bars += 8f + Wide(_sp) + 1f + 13f;
                w = Mathf.Max(w, bars + 6f);
            }
            w = Mathf.Clamp(Mathf.Ceil(w) + 14f, 150f, 520f);
            if (Mathf.Abs(_board.sizeDelta.x - w) < 0.5f) return;
            _ble.preferredWidth = w; _ble.minWidth = w;
            _board.sizeDelta = new Vector2(w, _board.sizeDelta.y);
        }

        internal static void Snug(Text t)
        {
            var le = t != null ? t.GetComponent<LayoutElement>() : null;
            if (le == null) return;
            float w = Mathf.Ceil(Wide(t)) + 1f;
            if (Mathf.Abs(le.preferredWidth - w) < 0.5f) return;
            le.preferredWidth = w;
            le.minWidth = w;
        }

        private static float Wide(Text t)
        {
            float w = Mathf.Max(t.preferredWidth, Measure(t.text, t.fontSize, t.fontStyle));
            if (string.IsNullOrEmpty(t.text) || t.font == null) return w;
            float scale = _canvas != null && _canvas.scaleFactor > 0.01f ? _canvas.scaleFactor : 1f;
            var settings = t.GetGenerationSettings(Vector2.zero);
            settings.scaleFactor = scale;
            float drawn = Gauge.GetPreferredWidth(t.text, settings) / scale;
            return Mathf.Max(w, drawn) + 2f;
        }

        internal static List<UserEnchantmentsResponseItem> Ordered(List<UserEnchantmentsResponseItem> items)
        {
            var sorted = new List<UserEnchantmentsResponseItem>(items.Count);
            foreach (var it in items) if (it.Highlighting == (int)EHighlightingType.Positive) sorted.Add(it);
            foreach (var it in items) if (it.Highlighting != (int)EHighlightingType.Positive && it.Highlighting != (int)EHighlightingType.Negative) sorted.Add(it);
            foreach (var it in items) if (it.Highlighting == (int)EHighlightingType.Negative) sorted.Add(it);
            return sorted;
        }

        internal static string Turns(int n)
        {
            int a = n % 10, b = n % 100;
            if (b >= 11 && b <= 14) return Lang.T("ходов");
            if (a == 1) return Lang.T("ход");
            if (a >= 2 && a <= 4) return Lang.T("хода");
            return Lang.T("ходов");
        }

        internal static bool Effects(int userId, out List<UserEnchantmentsResponseItem> items)
        {
            bool told = States.TryGetValue(userId, out items);
            if (told && items != null && items.Count > 0) return true;
            List<UserEnchantmentsResponseItem> rough;
            if (Rough.TryGetValue(userId, out rough) && rough != null && rough.Count > 0)
            {
                items = rough;
                return true;
            }
            if (told) return true;
            if (rough != null) { items = rough; return true; }
            return false;
        }

        internal static string StateName(UserEnchantmentsResponseItem it)
        {
            string key = "states.state_" + it.StateType + "_" + it.StateId + ".name";
            string name = ResourceStrings.GetString(key);
            if (name != key) return name;
            if (it.StateType == (int)EStateType.ActiveAbility || it.StateType == (int)EStateType.AbilityEffect || it.StateType == (int)EStateType.Aura)
            {
                string skill = "abilities.ability" + it.StateId + ".name";
                name = ResourceStrings.GetString(skill);
                if (name != skill) return name;
            }
            return Lang.F("состояние {0}/{1}", it.StateType, it.StateId);
        }

        internal static int Power(UserEnchantmentsResponseItem it)
        {
            int sum = 0;
            if (it.Sources != null) foreach (var s in it.Sources) sum += s.Power;
            return sum;
        }

        internal static string Sources(UserEnchantmentsResponseItem it, ICombatData cd, int self)
        {
            if (it.Sources == null || it.Sources.Count == 0) return "";
            var names = new List<string>();
            int myId = cd.MyCharacter != null ? cd.MyCharacter.UserId : 0;
            foreach (var s in it.Sources)
            {
                string n;
                if (myId > 0 && s.SourceUserId == myId) n = Lang.T("я");
                else
                {
                    var c = cd.GetCharacter(s.SourceUserId);
                    n = c != null && !string.IsNullOrEmpty(c.Login) ? c.Login : NameOf(s.SourceUserId);
                }
                if (n.Length > 0 && !names.Contains(n)) names.Add(n);
            }
            return string.Join(", ", names.ToArray());
        }
    }
}
