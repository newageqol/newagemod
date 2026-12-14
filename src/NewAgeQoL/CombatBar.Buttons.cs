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
        private static Sprite ChaseFace()
        {
            var one = ChaseButton();
            if (one == null) { _chaseId = int.MinValue; _chaseArt = null; return Icons.Blades(); }
            if (!Quickslots.Faded(_chaseArt) && _chaseId == one.Id && _chaseAtlas == one.Unity3DCombatIconAtlasId
                && _chaseKind == one.QuickButtonType) return _chaseArt;
            try
            {
                var sprite = AtlasUtils.GetQuickButtonSprite(one);
                if (Quickslots.Faded(sprite))
                {
                    _chaseId = int.MinValue;
                    _chaseArt = null;
                    return Icons.Blades();
                }
                _chaseId = one.Id;
                _chaseAtlas = one.Unity3DCombatIconAtlasId;
                _chaseKind = one.QuickButtonType;
                _chaseArt = sprite;
                return sprite;
            }
            catch { return Icons.Blades(); }
        }

        private static IQuickButton ChaseButton()
        {
            IQuickButton first = null;
            foreach (var one in SkillList.Of(SkillList.Kind.Tricks))
            {
                if (one == null) continue;
                if (one.Id != DodgesButtonStateHolder.HantingOnButtonId && one.Id != DodgesButtonStateHolder.HantingOffButtonId) continue;
                if (first == null) first = one;
                if (one.Enabled) return one;
            }
            return first;
        }

        private static void Chase()
        {
            var one = ChaseButton();
            if (one == null) { Plugin.Trace("[bar] no pursuit among dodges"); return; }
            SkillList.Use(one.Id);
        }

        private static Button Knob(GameObject source)
        {
            if (source == null) return null;
            Button button = null;
            try
            {
                if (!_knobWired)
                {
                    _knobWired = true;
                    _endField = AccessTools.Field(typeof(EndPhaseButton), "EndButton");
                    _stateField = AccessTools.Field(typeof(BaseStateButton), "Button");
                }
                var phase = source.GetComponent<EndPhaseButton>();
                if (phase != null) button = _endField?.GetValue(phase) as Button;
                var state = source.GetComponent<BaseStateButton>();
                if (button == null && state != null) button = _stateField?.GetValue(state) as Button;
            }
            catch (Exception e) { Plugin.Caught("[bar] game button: " + e.Message); }
            if (button == null) button = source.GetComponent<Button>();
            if (button == null) button = source.GetComponentInChildren<Button>(true);
            return button;
        }

        private static bool Alive(Seated seat)
        {
            var source = seat.Source;
            if (source == null || !source.activeInHierarchy) return false;
            if (seat.Game == null) seat.Game = Knob(source);
            var button = seat.Game;
            return button == null || button.interactable;
        }

        private static bool Switch(GameObject source)
        {
            return source != null && source.GetComponent<EndPhaseButton>() == null
                   && source.GetComponent<BaseStateButton>() != null;
        }

        private static bool Stuck(GameObject source)
        {
            if (source == null || !Spectate.Peeking) return false;
            return source.name.IndexOf("Phase", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Click(GameObject source)
        {
            if (Stuck(source)) { Spectate.Exit(); Plugin.Trace("[bar] leaving spectate"); return; }
            if (source == null) return;
            if (!Switch(source)) Pressed[source] = Time.unscaledTime;
            try
            {
                var phase = source.GetComponent<EndPhaseButton>();
                if (phase != null)
                {
                    phase.OnClick();
                    Plugin.Trace("[bar] phase end via game button");
                    return;
                }
                var own = Knob(source);
                if (own != null && own.interactable)
                {
                    own.onClick.Invoke();
                    Plugin.Trace("[bar] pressed " + source.name + " via its button");
                    return;
                }
                if (!source.activeInHierarchy) return;
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(source, pointer, ExecuteEvents.pointerClickHandler);
                Plugin.Trace("[bar] pressed " + source.name);
            }
            catch (Exception e) { Plugin.Caught("[bar] press " + source.name + ": " + e.Message); }
        }

        private static void Pulse()
        {
            if (Faces2.Count == 0) return;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Beat);
            foreach (var seat in Faces2)
            {
                var glow = seat.Glow;
                if (glow == null) continue;
                float want = seat.Ready ? Mathf.Lerp(0.25f, 1f, wave) : 0f;
                var c = glow.color;
                if (Mathf.Abs(c.a - want) < 0.01f) continue;
                c.a = want;
                glow.color = c;
            }
        }

        private static bool Settling()
        {
            try { return Strike.Calculating; }
            catch (Exception e) { Plugin.Caught("[bar] round state: " + e.Message); return false; }
        }

        private static void Shade()
        {
            bool settling = Settling();
            foreach (var seat in Faces2)
            {
                if (seat.Pic == null) continue;
                var mirror = seat.Mirror;
                var look = mirror != null ? mirror.sprite : null;
                if (look != null && look.texture != null && seat.Raw != look)
                {
                    seat.Raw = look;
                    seat.Pic.sprite = Shaped(look, seat.Left);
                }
                bool drawn = seat.Pic.sprite != null;
                if (seat.Pic.enabled != drawn) seat.Pic.enabled = drawn;
                var source = seat.Source;
                bool live = Alive(seat) && (!settling || (source != null && source.GetComponent<EndPhaseButton>() != null));
                if (!live && Stuck(source)) live = true;
                bool held = false;
                float age = -1f;
                float at;
                if (source != null && Pressed.TryGetValue(source, out at))
                {
                    age = Time.unscaledTime - at;
                    if (age < Wink) held = true;
                    if (age >= Flash && live) Pressed.Remove(source);
                }
                var calm = live ? Color.white : new Color(0.62f, 0.62f, 0.62f, 0.92f);
                var tint = calm;
                float pop = 1f;
                if (age >= 0f && age < Flash)
                {
                    float step = age / Flash;
                    tint = Color.Lerp(new Color(1.9f, 1.75f, 1.15f, 1f), calm, step * step);
                    pop = 0.82f + 0.18f * Mathf.Sqrt(step);
                }
                if (seat.Pic.color != tint) seat.Pic.color = tint;
                var swell = new Vector3(pop, pop, 1f);
                if ((seat.Pic.transform.localScale - swell).sqrMagnitude > 0.00005f) seat.Pic.transform.localScale = swell;
                bool usable = live && !held;
                seat.Ready = usable;
                if (seat.Press != null && seat.Press.interactable != usable) seat.Press.interactable = usable;
            }
        }

        private static void Faces()
        {
            try
            {
                var ctrl = Controllers.Get<EnchantmentPanelsController>();
                if (ctrl == null) return;
                Strip(Face(ctrl, "MyCharacterPanel"), ref _bare, true);
                Strip(Face(ctrl, "SelectedCharacterPanel"), ref _picked, false);
            }
            catch (Exception e) { Plugin.Caught("[bar] fighter panels: " + e.Message); }
        }

        private static void Strip(GameObject go, ref Bare slot, bool mine)
        {
            if (go == null) return;
            if (slot == null || slot.Root == null || slot.Root.gameObject != go)
            {
                Unstrip(ref slot);
                var panel = go.GetComponent<AbstractCharacterPanel>();
                var grid = panel != null ? AccessTools.Field(typeof(AbstractCharacterPanel), "enchantmentsPanel")?.GetValue(panel) as Component : null;
                if (grid == null) { Cover(go); return; }
                var root = (RectTransform)go.transform;
                slot = new Bare { Root = root, Grid = (RectTransform)grid.transform, Home = root.anchoredPosition };
                Plugin.Trace(mine ? "[bar] own fighter panel hidden, effects column kept" : "[bar] picked fighter panel hidden, effects column kept");
            }
            Hollow(slot, slot.Root, slot.Grid);
            if (mine)
            {
                Shift(slot);
                EffectColumn.Mine.Hide();
                return;
            }
            Veil(slot);
            EffectColumn.Picked.Tick(go.GetComponent<AbstractCharacterPanel>());
        }

        private static void Hollow(Bare bare, Transform node, Transform grid)
        {
            foreach (var paint in node.GetComponents<Graphic>())
            {
                if (paint == null) continue;
                if (!bare.Paint.ContainsKey(paint)) bare.Paint[paint] = paint.enabled;
                if (paint.enabled) paint.enabled = false;
            }
            for (int i = 0; i < node.childCount; i++)
            {
                var child = node.GetChild(i);
                if (child == grid) continue;
                if (grid.IsChildOf(child)) { Hollow(bare, child, grid); continue; }
                var group = child.GetComponent<CanvasGroup>();
                bool ours = group == null;
                if (ours) group = child.gameObject.AddComponent<CanvasGroup>();
                if (!bare.Groups.ContainsKey(group))
                    bare.Groups[group] = new WasOn { Alpha = group.alpha, Blocks = group.blocksRaycasts, Ours = ours };
                if (group.alpha != 0f) group.alpha = 0f;
                if (group.blocksRaycasts) group.blocksRaycasts = false;
            }
        }

        private static void Shift(Bare bare)
        {
            var parent = bare.Root.parent;
            if (parent == null || bare.Grid == null) return;
            float kx = parent.lossyScale.x, ky = parent.lossyScale.y;
            if (kx < 0.001f || ky < 0.001f) return;
            var canvas = bare.Root.GetComponentInParent<Canvas>();
            var top = canvas != null ? canvas.rootCanvas : null;
            Camera eye = top != null && top.renderMode != RenderMode.ScreenSpaceOverlay ? top.worldCamera : null;

            bare.Grid.GetWorldCorners(StateCorners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(eye, StateCorners[0]);
            Vector2 high = RectTransformUtility.WorldToScreenPoint(eye, StateCorners[2]);
            Vector2 moved = bare.Root.anchoredPosition - bare.Home;
            float left = low.x - moved.x * kx;
            float roof = high.y - moved.y * ky;

            float wantLeft = StatesGap * kx;
            float wantRoof = Screen.height - StatesTop * ky;
            var column = SideButtons.LeftPanel;
            if (column != null)
            {
                var own = column.GetComponentInParent<Canvas>();
                var ownTop = own != null ? own.rootCanvas : null;
                Camera ownEye = ownTop != null && ownTop.renderMode != RenderMode.ScreenSpaceOverlay ? ownTop.worldCamera : null;
                column.GetWorldCorners(StateCorners);
                Vector2 edge = RectTransformUtility.WorldToScreenPoint(ownEye, StateCorners[2]);
                wantLeft = edge.x + StatesGap * kx;
                wantRoof = edge.y;
            }

            var spot = bare.Home + new Vector2((wantLeft - left) / kx, (wantRoof - roof) / ky);
            if ((bare.Root.anchoredPosition - spot).sqrMagnitude > 1f) bare.Root.anchoredPosition = spot;
        }

        private static void Unstrip(ref Bare slot)
        {
            var bare = slot;
            slot = null;
            if (bare == null) return;
            foreach (var pair in bare.Groups)
            {
                if (pair.Key == null) continue;
                if (pair.Value.Ours) { UnityEngine.Object.Destroy(pair.Key); continue; }
                pair.Key.alpha = pair.Value.Alpha;
                pair.Key.blocksRaycasts = pair.Value.Blocks;
            }
            foreach (var pair in bare.Paint)
                if (pair.Key != null) pair.Key.enabled = pair.Value;
            if (bare.Root != null) bare.Root.anchoredPosition = bare.Home;
        }

        private static GameObject Face(EnchantmentPanelsController ctrl, string name)
        {
            try
            {
                var part = AccessTools.Property(typeof(EnchantmentPanelsController), name)?.GetValue(ctrl) as Component;
                return part != null ? part.gameObject : null;
            }
            catch { return null; }
        }

        private static void Cover(GameObject go)
        {
            if (go == null) return;
            if (!Veiled.ContainsKey(go)) Veiled[go] = go.activeSelf;
            if (go.activeSelf) go.SetActive(false);
        }

        internal static void Keep()
        {
            if (_strip == null) return;
            foreach (var pair in Veiled)
            {
                var go = pair.Key;
                if (go != null && go.activeSelf) go.SetActive(false);
            }
            Shade();
        }

        private static void Uncover()
        {
            foreach (var pair in Veiled)
            {
                var go = pair.Key;
                if (go == null) continue;
                if (go.activeSelf != pair.Value) go.SetActive(pair.Value);
            }
            Veiled.Clear();
            Unstrip(ref _bare);
            Unstrip(ref _picked);
            EffectColumn.Mine.Hide();
            EffectColumn.Picked.Hide();
        }

        private static void Mute()
        {
            if (_muted) return;
            try
            {
                var dispatcher = HotkeyDispatcher.Instance;
                if (dispatcher == null) return;
                foreach (var action in Silenced)
                {
                    Kept[action] = Handler(action);
                    dispatcher.ClearHandler(action);
                }
                _muted = true;
                Plugin.Trace("[bar] no longer listening to dodge and item keys");
            }
            catch (Exception e) { Plugin.Caught("[bar] dodge key: " + e.Message); }
        }

        private static void Unmute()
        {
            if (!_muted) return;
            _muted = false;
            try
            {
                var dispatcher = HotkeyDispatcher.Instance;
                if (dispatcher == null) { Kept.Clear(); return; }
                foreach (var action in Silenced)
                {
                    HotkeyHandler back;
                    if (!Kept.TryGetValue(action, out back) || back == null) back = Handler(action);
                    if (back != null) dispatcher.RegisterHandler(action, back);
                }
                Kept.Clear();
                Plugin.Seldom("[bar] dodge and item keys returned to the game");
            }
            catch (Exception e) { Plugin.Caught("[bar] key return: " + e.Message); }
        }

        private static HotkeyHandler Handler(EHotkeyActions action)
        {
            foreach (var one in UnityEngine.Object.FindObjectsOfType<HotkeyHandler>())
                if (one != null && one.GetAction() == action) return one;
            return null;
        }

        internal static void Drop()
        {
            _need = 0f;
            if (_stripGo == null && Held.Count == 0 && Veiled.Count == 0 && _bare == null && _picked == null && !_muted) return;
            foreach (var pair in Held)
            {
                try
                {
                    var rt = pair.Key as RectTransform;
                    var was = pair.Value;
                    if (rt == null || was == null) continue;
                    if (was.Home != null)
                    {
                        rt.SetParent(was.Home, false);
                        rt.SetSiblingIndex(was.Index);
                    }
                    rt.localScale = was.Scale;
                    rt.anchorMin = was.Min;
                    rt.anchorMax = was.Max;
                    rt.pivot = was.Pivot;
                    rt.anchoredPosition = was.Pos;
                    rt.sizeDelta = was.Size;
                }
                catch (Exception e) { Plugin.Caught("[bar] button return: " + e.Message); }
            }
            Held.Clear();
            Top.Clear();
            Seats.Clear();
            Faces2.Clear();
            Pressed.Clear();
            Uncover();
            Unmute();
            for (int i = 0; i < Extra.Length; i++) Extra[i] = null;
            if (_stripGo != null) UnityEngine.Object.Destroy(_stripGo);
            _stripGo = null;
            _strip = null;
            _clock = null;
            _top = null;
            _mid = null;
            _hold = null;
            _round = null;
            _time = null;
            Digits.Clear();
            _roundSaid = null;
            _countSaid = int.MinValue;
            _countText = null;
            _tabWide = 0f;
        }
    }

    [HarmonyPatch(typeof(EnchantmentPanelsController), "OnCharacterSelection")]
    internal static class CombatBarSelectionPatch
    {
        private static void Postfix() => CombatBar.Keep();
    }

    [HarmonyPatch(typeof(EnchantmentPanelsController), "OnCharacterPanelClick")]
    internal static class CombatBarPanelClickPatch
    {
        private static void Postfix() => CombatBar.Keep();
    }
}
