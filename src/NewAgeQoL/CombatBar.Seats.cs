using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class CombatBar
    {
        private static RectTransform Zone(string name, Vector2 anchor, Vector2 pivot, Vector2 spot, float tall)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_strip, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = spot;
            rt.sizeDelta = new Vector2(0f, tall);
            return rt;
        }

        internal static float Need
        {
            get
            {
                int count = SkillList.TrickCount;
                if (count <= 0) return Mathf.Max(_need, Roomy);
                float row = count * (SmallSide + SkillList.Gap) - SkillList.Gap;
                float left = row + Pad + Space + Split + PairHalf;
                float right = PairHalf + Space + Split + Extra.Length * (SmallSide + Space) + Pad;
                float want = Mathf.Max(left, right) * 2f;
                if (want > _need) _need = want;
                return Mathf.Max(_need, Roomy);
            }
        }

        private static void Place()
        {
            _strip.anchorMin = _strip.anchorMax = new Vector2(0.5f, 0f);
            _strip.pivot = new Vector2(0.5f, 0f);
            var size = new Vector2(ChatDock.Span, High);
            if (_strip.sizeDelta != size) _strip.sizeDelta = size;
            var spot = new Vector2(0f, ChatDock.PanelHeight);
            if (_strip.anchoredPosition != spot) _strip.anchoredPosition = spot;
        }

        private static void Grab()
        {
            var ctrl = Controllers.Get<CombatButtonsController>();
            var timer = Clock();
            Component phase = Part(ctrl, "EndPhaseButton");
            if (phase == null) phase = Knob();
            Component attack = Part(ctrl, "AttackButton");

            Take(timer, _hold, Top);
            if (phase != null && (timer == null || !phase.transform.IsChildOf(timer.transform))) Seat(phase, 0);
            Seat(attack, 1);
        }

        private static Sprite InfoFace()
        {
            var drawn = Icons.Flash("info");
            if (drawn != null) return drawn;
            try
            {
                var holder = VisualPrefabsHolder.Instance;
                var own = holder != null ? holder.UserContextMenuInfoSprite : null;
                return Quickslots.Faded(own) ? Icons.Head() : own;
            }
            catch { return Icons.Head(); }
        }

        private static void Card()
        {
            try
            {
                var cd = FighterHint.Cd();
                if (cd == null) return;
                int id = FighterHint.Under(cd, false);
                var who = id != 0 ? cd.GetCharacter(id) : cd.SelectedCharacter;
                if (who == null) { Plugin.Trace("[bar] info: no fighter selected"); return; }

                if (who.UserId > 0)
                {
                    var ctrl = Controllers.Get<UserInfoWindowController>();
                    if (ctrl == null) return;
                    ctrl.ShowUserInfoDialog(who.UserId, who.Login);
                    Plugin.Trace("[bar] info on " + (who.Login ?? who.UserId.ToString()));
                    return;
                }

                var beast = Controllers.Get<MonsterInfoWindowController>();
                if (beast == null) return;
                MonsterCard.Show(beast, who.UserId, who.Race);
                Plugin.Trace("[bar] info on mob, race " + who.Race);
            }
            catch (Exception e) { Plugin.Caught("[bar] info: " + e.Message); }
        }

        private static bool Stale()
        {
            if (!ReferenceEquals(_clock, null) && _clock == null) return true;
            foreach (var pair in Held)
                if (pair.Key == null || pair.Value.Home == null) return true;
            return false;
        }

        private static void WireClock()
        {
            if (_clockWired) return;
            _clockWired = true;
            var found = new FieldInfo[Pieces.Length];
            for (int i = 0; i < Pieces.Length; i++)
            {
                try { found[i] = AccessTools.Field(typeof(PhaseTimerScript), Pieces[i]); }
                catch (Exception e) { Plugin.Caught("[bar] clock " + Pieces[i] + ": " + e.Message); }
            }
            _clockFields = found;
            try { _phaseField = AccessTools.Field(typeof(PhaseTimerScript), "_endPhaseButton"); }
            catch (Exception e) { Plugin.Caught("[bar] phase button: " + e.Message); }
        }

        private static PhaseTimerScript Script()
        {
            if (_clock != null) return _clock;
            var script = UnityEngine.Object.FindObjectOfType<PhaseTimerScript>();
            if (script == null)
                foreach (var one in Resources.FindObjectsOfTypeAll<PhaseTimerScript>())
                    if (one != null && one.gameObject.scene.IsValid()) { script = one; break; }
            _clock = script;
            return script;
        }

        private static Component Clock()
        {
            var script = Script();
            if (script == null) return null;
            WireClock();
            var parts = Parts;
            parts.Clear();
            for (int i = 0; i < _clockFields.Length; i++)
            {
                if (_clockFields[i] == null) continue;
                Component part = null;
                try { part = _clockFields[i].GetValue(script) as Component; }
                catch (Exception e) { Plugin.Caught("[bar] clock " + Pieces[i] + ": " + e.Message); }
                var rt = part != null ? part.transform as RectTransform : null;
                if (rt != null) parts.Add(rt);
            }
            if (parts.Count == 0) return script.transform is RectTransform ? script : null;
            if (_strip != null && parts[0].IsChildOf(_strip)) return null;

            var node = parts[0].parent as RectTransform;
            while (node != null)
            {
                bool all = true;
                foreach (var part in parts) if (!part.IsChildOf(node)) { all = false; break; }
                if (all) break;
                node = node.parent as RectTransform;
            }
            if (node == null || node.GetComponent<Canvas>() != null) return parts[0];

            while (true)
            {
                var up = node.parent as RectTransform;
                if (up == null || up.GetComponent<Canvas>() != null) break;
                if (up.rect.height <= 0f || up.rect.height >= 120f) break;
                node = up;
            }
            if (!Held.ContainsKey(node)) Plugin.Fresh("[bar] phase clock: " + Chain(node));
            return node;
        }

        private static string Chain(RectTransform node)
        {
            var text = new StringBuilder();
            for (var at = node; at != null && text.Length < 400; at = at.parent as RectTransform)
            {
                if (text.Length > 0) text.Append(" < ");
                text.Append(at.name).Append(' ').Append(Mathf.RoundToInt(at.rect.width)).Append('x').Append(Mathf.RoundToInt(at.rect.height));
            }
            return text.ToString();
        }

        private static Component Knob()
        {
            var script = Script();
            if (script == null) return null;
            WireClock();
            try { return _phaseField?.GetValue(script) as Component; }
            catch (Exception e) { Plugin.Caught("[bar] phase button: " + e.Message); return null; }
        }

        private static Component Part(CombatButtonsController ctrl, string name)
        {
            if (ctrl == null) return null;
            try { return AccessTools.Property(typeof(CombatButtonsController), name)?.GetValue(ctrl) as Component; }
            catch (Exception e) { Plugin.Caught("[bar] " + name + ": " + e.Message); return null; }
        }

        private static bool Ours(RectTransform rt)
        {
            return _strip != null && (rt == _strip || rt.IsChildOf(_strip));
        }

        private static Taken Remember(RectTransform rt)
        {
            return new Taken
            {
                Home = rt.parent,
                Index = rt.GetSiblingIndex(),
                Scale = rt.localScale,
                Min = rt.anchorMin,
                Max = rt.anchorMax,
                Pivot = rt.pivot,
                Pos = rt.anchoredPosition,
                Size = rt.sizeDelta,
            };
        }

        private static void Take(Component part, RectTransform host, List<RectTransform> row)
        {
            if (part == null || host == null) return;
            var rt = part.transform as RectTransform;
            if (rt == null || Held.ContainsKey(rt) || Ours(rt)) return;

            var box = rt.rect;
            if (box.width < 2f || box.height < 2f) { Curtain.Hide(rt); return; }

            Curtain.Show(rt);
            Held[rt] = Remember(rt);
            rt.SetParent(host, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(box.width, box.height);
            row.Add(rt);
            Plugin.Fresh("[bar] took " + rt.name + " " + Mathf.RoundToInt(box.width) + "x" + Mathf.RoundToInt(box.height));
        }

        private static void Seat(Component part, int index)
        {
            if (part == null || _mid == null) return;
            var rt = part.transform as RectTransform;
            if (rt == null || Held.ContainsKey(rt) || Ours(rt)) return;

            var box = rt.rect;
            if (box.width < 2f || box.height < 2f)
            {
                if (Time.unscaledTime < _since + 2f) { Curtain.Hide(rt); return; }
                box = new Rect(0f, 0f, 138f, 137f);
            }

            var frame = Frame(index);
            var face = Face(rt);
            var still = Still(rt);
            Held[rt] = Remember(rt);
            rt.SetParent(frame, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(box.width, box.height);
            rt.localScale = new Vector3(0.001f, 0.001f, 1f);
            Curtain.Show(rt);
            Picture(frame, still, still != null ? null : face, rt.gameObject, index == 0);
            var shown = still != null ? still : face != null ? face.sprite : null;
            Plugin.Fresh("[bar] placed " + rt.name + " " + Mathf.RoundToInt(box.width) + "x" + Mathf.RoundToInt(box.height)
                + (shown != null ? ", image " + shown.name + (still != null ? " own" : " live") : ", no image"));
        }

        private static float Wide(int count)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                if (i == 0) sum += CellSide + TimerW;
                else if (i == 1) sum += CellSide + Space + Split;
                else sum += SmallSide + Space;
            }
            return sum;
        }

        private static RectTransform Frame(int index)
        {
            while (Seats.Count <= index)
            {
                var go = new GameObject("seat", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(RectMask2D));
                go.transform.SetParent(_mid, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                float side = Seats.Count < 2 ? CellSide : SmallSide;
                rt.sizeDelta = new Vector2(side, side);
                rt.anchoredPosition = new Vector2(Wide(Seats.Count), 0f);

                bool round = Seats.Count >= 2;
                var back = go.GetComponent<Image>();
                back.color = round ? WardrobeLook.Card : Color.clear;
                back.sprite = OnlineWindow.Disc();
                back.type = Image.Type.Simple;
                back.raycastTarget = false;

                go.GetComponent<Outline>().enabled = false;
                go.GetComponent<RectMask2D>().enabled = false;

                if (round)
                {
                    var ringGo = new GameObject("ring", typeof(RectTransform), typeof(Image));
                    ringGo.transform.SetParent(go.transform, false);
                    OnlineWindow.Place((RectTransform)ringGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                    var ring = ringGo.GetComponent<Image>();
                    ring.sprite = OnlineWindow.Ring();
                    ring.color = new Color32(150, 170, 190, 90);
                    ring.raycastTarget = false;
                    ringGo.transform.SetAsLastSibling();
                }

                Seats.Add(rt);
            }
            _mid.sizeDelta = new Vector2(Mathf.Max(0f, Wide(Seats.Count) - Space), High);
            return Seats[index];
        }

        private static Sprite Still(RectTransform rt)
        {
            try
            {
                var phase = rt.GetComponent<EndPhaseButton>();
                if (phase != null)
                {
                    var own = AccessTools.Field(typeof(EndPhaseButton), "EnabledSprite")?.GetValue(phase) as Sprite;
                    if (own != null) return own;
                }
                var state = rt.GetComponent<BaseStateButton>();
                if (state != null && state.NormalSprite != null) return state.NormalSprite;
            }
            catch (Exception e) { Plugin.Caught("[bar] own image: " + e.Message); }
            return null;
        }

        private static Image Face(RectTransform rt)
        {
            Image own = null;
            Component plate = null, badge = null;
            try
            {
                var phase = rt.GetComponent<EndPhaseButton>();
                if (phase != null) own = AccessTools.Field(typeof(EndPhaseButton), "BackgroundImage")?.GetValue(phase) as Image;
                var state = rt.GetComponent<BaseStateButton>();
                if (own == null && state != null) own = AccessTools.Field(typeof(BaseStateButton), "ButtonImage")?.GetValue(state) as Image;
                var command = rt.GetComponent<BaseCommandButton>();
                if (command != null) plate = AccessTools.Field(typeof(BaseCommandButton), "BottomImage")?.GetValue(command) as Component;
                var sector = rt.GetComponent<SimpleSectorButtonSelector>();
                if (sector != null) badge = AccessTools.Field(typeof(SimpleSectorButtonSelector), "RechargeImage")?.GetValue(sector) as Component;
            }
            catch (Exception e) { Plugin.Caught("[bar] button parts: " + e.Message); }

            Image best = null, clean = null, top = null;
            var told = new StringBuilder();
            foreach (var art in rt.GetComponentsInChildren<Image>(true))
            {
                if (art == null || art.sprite == null) continue;
                string tag = art.name;
                bool skip = (plate != null && art.transform.IsChildOf(plate.transform))
                    || (badge != null && art.transform.IsChildOf(badge.transform))
                    || tag.IndexOf("fon", StringComparison.OrdinalIgnoreCase) >= 0
                    || tag.IndexOf("placeholder", StringComparison.OrdinalIgnoreCase) >= 0
                    || tag.IndexOf("bottom", StringComparison.OrdinalIgnoreCase) >= 0
                    || art.color.a < 0.5f;
                told.Append(tag).Append('=').Append(art.sprite.name).Append(art == own ? "(own) " : skip ? "(skip) " : " ");
                if (skip) continue;
                best = art;
                if (top == null && (tag.IndexOf("TopImage", StringComparison.OrdinalIgnoreCase) >= 0
                                    || tag.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0)) top = art;
                if (clean == null && art.sprite.name.IndexOf("fon", StringComparison.OrdinalIgnoreCase) < 0) clean = art;
            }
            Plugin.Fresh("[bar] images " + rt.name + ": " + told);
            if (own != null && own.sprite != null) return own;
            return top != null ? top : clean != null ? clean : best;
        }

        private static void Picture(RectTransform frame, Sprite still, Image face, GameObject source, bool left)
        {
            var go = new GameObject("pic", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(frame, false);
            OnlineWindow.Place((RectTransform)go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var pic = go.GetComponent<Image>();
            var raw = still != null ? still : face != null ? face.sprite : null;
            var own = Icons.Flash(left ? "bar_phase" : "bar_attack");
            pic.sprite = own != null ? own : Shaped(raw, left);
            pic.enabled = pic.sprite != null;
            pic.preserveAspect = false;
            var press = go.GetComponent<Button>();
            press.targetGraphic = pic;
            var colors = press.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            press.colors = colors;
            press.onClick.AddListener(() => Click(source));
            Image glow = null;
            var ring = own != null ? Icons.Flash(left ? "bar_glow_left" : "bar_glow_right") : null;
            if (ring != null)
            {
                var ringGo = new GameObject("glow", typeof(RectTransform), typeof(Image));
                ringGo.transform.SetParent(frame, false);
                OnlineWindow.Place((RectTransform)ringGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-Halo, -Halo), new Vector2(Halo, Halo));
                glow = ringGo.GetComponent<Image>();
                glow.sprite = ring;
                glow.raycastTarget = false;
                var tint = left ? new Color(1f, 0.86f, 0.45f, 0f) : new Color(1f, 0.55f, 0.45f, 0f);
                glow.color = tint;
                ringGo.transform.SetAsLastSibling();
            }
            Faces2.Add(new Seated { Source = source, Pic = pic, Press = press, Mirror = own != null ? null : face, Raw = raw, Left = left, Glow = glow });
        }

        private static void Effects()
        {
            Make(0, "chase", ChaseFace, Chase, ChaseTip);
            Make(1, "effects", () => Icons.Flash("effects"), EffectsWindow.Toggle, () => Lang.T("Эффекты в бою"));
            Make(2, "team", () => Icons.Flash("team"), ChatDock.TeamAim, () => Lang.T("Написать команде"));
            Make(3, "info", InfoFace, Card, () => Lang.T("Информация о выбранном бойце"));
            Make(BlockSlot, "block", BlockFace, Block, () => Lang.T("Блок: голова и случайная точка"));
            BlockState();
            Lay(Spectate.Peeking);
        }

        private static void Lay(bool peeking)
        {
            if (_mid == null || Seats.Count < 3 || Seats[2] == null) return;
            var chase = Seats[2].gameObject;
            if (chase.activeSelf == peeking)
            {
                chase.SetActive(!peeking);
                Plugin.Trace("[bar] pursuit button " + (peeking ? "hidden while spectating" : "shown"));
            }
            int blockAt = 2 + BlockSlot;
            var block = Seats.Count > blockAt ? Seats[blockAt] : null;
            bool blockOn = !peeking && Plugin.CfgBlockButton != null && Plugin.CfgBlockButton.Value;
            if (block != null && block.gameObject.activeSelf != blockOn) block.gameObject.SetActive(blockOn);
            float x = Wide(2);
            if (block != null) Put(block, ref x);
            for (int i = 2; i < Seats.Count; i++)
                if (i != blockAt) Put(Seats[i], ref x);
            var size = new Vector2(Mathf.Max(0f, x - Space), High);
            if (_mid.sizeDelta != size) _mid.sizeDelta = size;
        }

        private static void Put(RectTransform seat, ref float x)
        {
            if (seat == null || !seat.gameObject.activeSelf) return;
            var spot = new Vector2(x, seat.anchoredPosition.y);
            if (seat.anchoredPosition != spot) seat.anchoredPosition = spot;
            x += SmallSide + Space;
        }

        private static string ChaseTip()
        {
            var one = ChaseButton();
            string name = one != null ? SkillList.Spoken(one.Name) : null;
            return string.IsNullOrEmpty(name) ? Lang.T("Преследование") : name;
        }

        private static void Make(int slot, string name, Func<Sprite> face, UnityEngine.Events.UnityAction act, Func<string> tip)
        {
            if (_mid == null) return;
            if (Extra[slot] != null)
            {
                var live = Extra[slot].GetComponentInChildren<Image>();
                if (live != null)
                {
                    var now = face();
                    if (!Quickslots.Faded(now) && live.sprite != now) live.sprite = now;
                    bool shown = !Quickslots.Faded(live.sprite);
                    if (live.enabled != shown) live.enabled = shown;
                }
                return;
            }

            var frame = Frame(2 + slot);
            if (frame == null) return;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(frame, false);
            float pad = slot == BlockSlot ? 5f : 3f;
            OnlineWindow.Place((RectTransform)go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(pad, pad), new Vector2(-pad, -pad));
            var icon = go.GetComponent<Image>();
            icon.sprite = face();
            icon.enabled = !Quickslots.Faded(icon.sprite);
            icon.preserveAspect = true;
            var press = go.GetComponent<Button>();
            press.targetGraphic = icon;
            press.onClick.AddListener(act);
            ChatDock.SlowTip(go, tip);
            Extra[slot] = go;
            Plugin.Trace("[bar] button \"" + name + "\" placed right of the combat buttons");
        }
    }
}
