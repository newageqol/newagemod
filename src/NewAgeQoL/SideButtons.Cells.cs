using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class SideButtons
    {
        private static void AddTrigger(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction<BaseEventData> call)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(call);
            trigger.triggers.Add(e);
        }

        internal static GameObject BuildCell(RectTransform parent, string name, float side,
                                             out Image icon, out Image frame, out Image background)
        {
            GameObject cell = null;
            GameObject go;
            if (cell != null)
            {
                go = Object.Instantiate(cell, parent);
                Clones.StripHotkeys(go, cell);
                go.SetActive(false);
                Strip(go);
                foreach (var tx in go.GetComponentsInChildren<Text>(true)) tx.gameObject.SetActive(false);
            }
            else
            {
                go = new GameObject("cell", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(parent, false);
                go.SetActive(false);
                var edge = new GameObject("frame", typeof(RectTransform), typeof(Image));
                edge.transform.SetParent(go.transform, false);
                edge.GetComponent<Image>().sprite = Edge();
            }
            go.name = name;

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            rt.sizeDelta = new Vector2(side, side);
            rt.SetAsLastSibling();

            background = null;
            frame = null;
            icon = null;
            foreach (var im in go.GetComponentsInChildren<Image>(true))
            {
                if (im.transform == rt) { background = im; continue; }
                var crt = (RectTransform)im.transform;
                crt.anchorMin = Vector2.zero;
                crt.anchorMax = Vector2.one;
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.offsetMin = Vector2.zero;
                crt.offsetMax = Vector2.zero;
                crt.localScale = Vector3.one;
                crt.localRotation = Quaternion.identity;
                im.raycastTarget = false;

                bool looksFrame = im.name.IndexOf("frame", System.StringComparison.OrdinalIgnoreCase) >= 0
                           || im.name.IndexOf("border", System.StringComparison.OrdinalIgnoreCase) >= 0
                           || im.name.IndexOf("highlight", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (looksFrame) frame = im;
                else if (icon == null) icon = im;
            }

            if (icon == null)
            {
                var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(rt, false);
                icon = iconGo.GetComponent<Image>();
                icon.raycastTarget = false;
                var irt = (RectTransform)iconGo.transform;
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                if (frame != null) ((RectTransform)frame.transform).SetAsLastSibling();
            }

            var clipGo = new GameObject("clip", typeof(RectTransform), typeof(RectMask2D));
            clipGo.transform.SetParent(rt, false);
            var clip = (RectTransform)clipGo.transform;
            clip.anchorMin = Vector2.zero;
            clip.anchorMax = Vector2.one;
            clip.pivot = new Vector2(0.5f, 0.5f);
            float edgePad = side * 0.1f;
            clip.offsetMin = new Vector2(edgePad, edgePad);
            clip.offsetMax = new Vector2(-edgePad, -edgePad);

            var iconRt = (RectTransform)icon.transform;
            iconRt.SetParent(clip, false);
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            float over = side * 0.06f;
            iconRt.offsetMin = new Vector2(-over, -over);
            iconRt.offsetMax = new Vector2(over, over);

            if (background != null)
            {
                background.enabled = true;
                background.raycastTarget = true;
                background.color = new Color(1f, 1f, 1f, 0f);
            }

            var backGo = new GameObject("back", typeof(RectTransform), typeof(Image));
            backGo.transform.SetParent(rt, false);
            backGo.transform.SetAsFirstSibling();
            var backRt = (RectTransform)backGo.transform;
            backRt.anchorMin = Vector2.zero;
            backRt.anchorMax = Vector2.one;
            float pad = side * 0.04f;
            backRt.offsetMin = new Vector2(pad, pad);
            backRt.offsetMax = new Vector2(-pad, -pad);
            var back = backGo.GetComponent<Image>();
            back.color = new Color(0.05f, 0.05f, 0.06f, 0.6f);
            back.raycastTarget = false;

            if (frame != null)
            {
                frame.gameObject.SetActive(true);
                frame.color = Color.white;
                frame.transform.SetAsLastSibling();
                Dress(frame);
            }
            return go;
        }

        private static void Create(Entry entry)
        {
            GameObject go = null;
            try
            {
                var host = Host();
                if (host == null) return;
                var parent = Panel(host, Side(entry));
                if (parent == null) return;

                go = BuildCell(parent, entry.Name, _cellSide, out var icon, out var frame, out var background);
                if (go == null) return;
                go.SetActive(false);
                float side = _cellSide;
                var rt = (RectTransform)go.transform;

                var sprite = Tile(entry) ?? entry.Sprite();
                icon.gameObject.SetActive(true);
                icon.enabled = true;
                icon.preserveAspect = true;
                icon.color = Color.white;
                if (sprite != null) icon.sprite = sprite;
                entry.Icon = icon;
                entry.Frame = frame;
                entry.Back = null;
                Flatten(entry, rt, side);
                if (frame != null) frame.enabled = false;

                if (entry.Badge != null) entry.Count = Badge(rt, side, entry.Badge(), entry.WhiteBadge);
                if (entry.Word != null) entry.Said = Said(rt, side);

                var button = go.GetComponent<Button>();
                if (button == null) button = go.AddComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                button.targetGraphic = background;
                button.interactable = true;
                var clickAction = entry.Click;
                var pressed = entry;
                button.onClick.AddListener(() =>
                {
                    Poke(pressed);
                    if (pressed.Usable != null && !pressed.Usable()) return;
                    Windows.Shut(pressed.Name);
                    clickAction();
                    if (pressed.Pop) ClosePop();
                });

                var trigger = go.GetComponent<EventTrigger>();
                if (trigger == null) trigger = go.AddComponent<EventTrigger>();
                trigger.triggers = new List<EventTrigger.Entry>();
                var hint = entry.Hint;
                AddTrigger(trigger, EventTriggerType.PointerEnter, _ => ShowHint(rt, hint()));
                AddTrigger(trigger, EventTriggerType.PointerExit, _ => HideHint());
                var right = entry.RightClick;
                if (right != null)
                    AddTrigger(trigger, EventTriggerType.PointerClick, data =>
                    {
                        var click = data as PointerEventData;
                        if (click == null || click.button != PointerEventData.InputButton.Right) return;
                        HideHint();
                        right(rt);
                    });

                entry.Go = go;
                go = null;
                Layout();
                Plugin.Trace("[buttons] " + entry.Name + " side " + side
                                    + ", frame " + (frame != null && frame.sprite != null ? frame.sprite.name : "none")
                                    + ", icon " + (sprite != null ? sprite.name : "none"));
            }
            catch (System.Exception e)
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                Plugin.Fault("[buttons] " + e);
            }
        }

        private static Text Said(RectTransform host, float side)
        {
            var go = new GameObject("word", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(side * 0.06f, 0f);
            rt.offsetMax = new Vector2(-side * 0.06f, 0f);
            rt.localScale = Vector3.one;
            var label = go.GetComponent<Text>();
            label.font = GameFont();
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = WardrobeLook.Bright;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = Mathf.Max(11, Mathf.RoundToInt(side * 0.26f));
            label.enabled = false;
            go.GetComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            return label;
        }

        private static Text Badge(RectTransform host, float side, string text, bool white)
        {
            var go = new GameObject("count", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(host, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(side * 0.1f, side * 0.06f);
            rt.offsetMax = new Vector2(-side * 0.1f, side * 0.4f);
            rt.localScale = Vector3.one;
            rt.SetAsLastSibling();

            var label = go.GetComponent<Text>();
            label.font = GameFont();
            label.fontSize = Mathf.Max(11, Mathf.RoundToInt(side * 0.27f));
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.LowerRight;
            label.color = white ? Color.white : WardrobeLook.Accent;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.text = text ?? "";

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            return label;
        }

        private static Sprite Pick(int tabFallback, params string[] names)
        {
            foreach (var name in names)
            {
                try
                {
                    var s = InCombatAtlas(name) ? AtlasUtils.GetQuickButtonSprite(name) : null;
                    if (Ok(s)) return s;
                    s = AtlasUtils.GetBottomPanelSprite(EBottomPanelAtlas.BottomPanel, name);
                    if (Ok(s)) return s;
                    s = AtlasUtils.GetBottomPanelSpriteByName(name);
                    if (Ok(s)) return s;
                }
                catch (System.Exception slip) { Plugin.Slip("[SideButtons.Cells]", slip); }
            }
            try
            {
                var s = AtlasUtils.GetThingTabImage((EThingTabType)tabFallback);
                if (Ok(s)) return s;
            }
            catch (System.Exception slip) { Plugin.Slip("[SideButtons.Cells]", slip); }
            return null;
        }

        private static Sprite Pick(string bottomPanelName, int tabFallback)
        {
            try
            {
                var s = AtlasUtils.GetBottomPanelSprite(EBottomPanelAtlas.BottomPanel, bottomPanelName);
                if (Ok(s)) return s;
                s = AtlasUtils.GetBottomPanelSpriteByName(bottomPanelName);
                if (Ok(s)) return s;
                s = AtlasUtils.GetThingTabImage((EThingTabType)tabFallback);
                if (Ok(s)) return s;
            }
            catch (System.Exception slip) { Plugin.Slip("[SideButtons.Cells]", slip); }
            return null;
        }

        private static bool Ok(Sprite s) => s != null && s.name != "unknown";

        private static bool InCombatAtlas(string name) =>
            AtlasesDatabase.Instance.GetData(new AtlasDatabaseKey(EAtlasType.COMBAT_ICONS_ATLAS, name)) != null;

        internal static void GoHome()
        {
            try
            {
                if (InCombat()) { Plugin.Trace("[buttons] return to town from combat is not allowed"); return; }
                if (ClaimLocked()) { Plugin.Trace("[buttons] return to town from a fight claim is not allowed"); return; }
                Travel.Cancel(Lang.T("ты вернулся в город"));
                TownWalk.Go();
            }
            catch (System.Exception e) { Plugin.Fault("[buttons] " + e.Message); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool ClaimLocked()
        {
            try { return IsScene(EUnityScene.ChaoticWait) || IsScene(EUnityScene.QuestCombatWait) || TeamFights.Here() == TournamentWait; }
            catch { return false; }
        }

        internal static bool SceneFresh
        {
            get
            {
                Scene();
                return Time.unscaledTime - _sceneAt < 3f;
            }
        }

        internal static string Scene()
        {
            if (!_sceneHooked)
            {
                _sceneHooked = true;
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (from, to) => { _scene = null; _sceneAt = Time.unscaledTime; };
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += (loaded, mode) => { _scene = null; _sceneAt = Time.unscaledTime; };
                UnityEngine.SceneManagement.SceneManager.sceneUnloaded += unloaded => _scene = null;
            }
            if (_scene != null) return _scene;
            try { _scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name ?? ""; }
            catch { return ""; }
            return _scene;
        }

        internal static bool IsScene(EUnityScene scene)
        {
            int id = (int)scene;
            if (!SceneNames.TryGetValue(id, out var name))
            {
                try { name = SceneNameOf?.Invoke(null, new object[] { scene }) as string; }
                catch { name = null; }
                SceneNames[id] = name;
            }
            return name != null ? Scene() == name : SceneWorkFlow.IsCurrentScene(scene);
        }

        internal static bool InCombat()
        {
            try { return IsScene(EUnityScene.CombatLocation); }
            catch { return false; }
        }

        internal static bool LoggedIn()
        {
            try
            {
                var ud = Controllers.User;
                return ud != null && ud.LoggedIn;
            }
            catch { return false; }
        }

        internal static bool InWorld()
        {
            try
            {
                var ud = Controllers.User;
                if (ud == null || !ud.LoggedIn) return false;
                return !IsScene(EUnityScene.Launch) && !IsScene(EUnityScene.CreateCharacter);
            }
            catch { return false; }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(BackgroundScreenshotMaker), "Start")]
    internal static class SideButtonsSnapshotPatch
    {
        private static void Postfix(BackgroundScreenshotMaker __instance)
        {
            SideButtons.ScreenshotTaken(__instance);
        }
    }
}
