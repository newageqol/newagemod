using System;
using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class LeftColumn
    {
        private static float _next;
        private static float _look;
        private static LeftBottomMenuScript _menu;
        private static bool _hidMenu;
        private static TopPanelView _top;
        private static GameObject _block;
        private static bool _hidBlock;

        internal const bool On = true;


        internal static bool TopBlockHidden => On;

        internal static void Tick()
        {
            try
            {
                Menu();
                Top();
                Keys();
            }
            catch (Exception e) { Plugin.Caught("[column] " + e.Message); }
        }

        private static float _keysAt;
        private static KeyCode _bagKey, _dailyKey;

        private static void Keys()
        {
            if (!_hidMenu || !On) return;
            if (Time.unscaledTime >= _keysAt)
            {
                _keysAt = Time.unscaledTime + 2f;
                var bag = Key(EHotkeyActions.Inventory);
                var daily = Key(EHotkeyActions.DailyTasks);
                if (bag != _bagKey || daily != _dailyKey) Plugin.Trace("[column] keys: bag " + bag + ", quests " + daily);
                _bagKey = bag;
                _dailyKey = daily;
            }
            if (_bagKey == KeyCode.None && _dailyKey == KeyCode.None) return;
            if (!Input.anyKeyDown || Typing()) return;
            if (_bagKey != KeyCode.None && Input.GetKeyDown(_bagKey))
            {
                Plugin.Trace("[column] bag by key " + _bagKey);
                try { Spells.Menu(UserMenuController.ETabs.Inventory); }
                catch (Exception e) { Plugin.Caught("[column] bag key: " + e.Message); }
            }
            if (_dailyKey != KeyCode.None && Input.GetKeyDown(_dailyKey))
            {
                try { DependencyContainer.GetContainer()?.Resolve<DailyTasksWindowController>()?.OpenByButton(); }
                catch (Exception e) { Plugin.Caught("[column] quests key: " + e.Message); }
            }
        }

        private static bool Typing()
        {
            var system = UnityEngine.EventSystems.EventSystem.current;
            var picked = system != null ? system.currentSelectedGameObject : null;
            var field = picked != null ? picked.GetComponent<UnityEngine.UI.InputField>() : null;
            return field != null && field.isFocused;
        }

        private static KeyCode Key(EHotkeyActions action)
        {
            try
            {
                var dispatcher = HotkeyDispatcher.Instance;
                if (dispatcher == null) return KeyCode.None;
                var call = AccessTools.Method(typeof(HotkeyDispatcher), "GetKeyCodeByAction", new[] { typeof(EHotkeyActions) });
                var got = call != null ? call.Invoke(dispatcher, new object[] { action }) : null;
                if (got is KeyCode key) return key;
                if (got is int code) return (KeyCode)code;
            }
            catch (Exception e) { Plugin.Caught("[column] key " + action + ": " + e.Message); }
            return KeyCode.None;
        }

        internal static void Keep()
        {
            try
            {
                Menu();
                Top();
            }
            catch (Exception e) { Plugin.Caught("[column] late frame: " + e.Message); }
        }

        internal static void Squash(LeftBottomMenuScript menu)
        {
            if (menu == null || !On) return;
            if (menu.gameObject.activeSelf) menu.gameObject.SetActive(false);
            _menu = menu;
            _hidMenu = true;
        }

        internal static void Meet(TopPanelView view)
        {
            if (view == null) return;
            if (_top != view) { _top = view; _block = null; }
            _panelAt = 0f;
            Cover(view, On);
        }

        internal static void Meet(LeftBottomMenuScript menu)
        {
            if (menu != null) _menu = menu;
        }

        private static bool Slow(ref float when)
        {
            if (Time.unscaledTime < when) return false;
            when = Time.unscaledTime + (SideButtons.SceneFresh ? 0.5f : 2f);
            return true;
        }

        private static float _tall = 65f;
        private static GameObject _topPanel;
        private static float _panelAt;

        internal static float TopHeight()
        {
            try
            {
                if (_topPanel == null && Slow(ref _panelAt)) _topPanel = GameObject.Find("Canvas/TopPanel");
                var panel = _topPanel;
                if (panel == null || !panel.activeInHierarchy) return _tall;
                if (_hidBlock && _block != null && _block == panel) return _tall;
                var rt = panel.transform as RectTransform;
                if (rt != null && rt.rect.height > 1f) _tall = rt.rect.height;
                return _tall;
            }
            catch { return _tall; }
        }

        private static void Menu()
        {
            var menu = Find();
            if (menu == null || !On || !menu.gameObject.activeSelf) return;
            menu.gameObject.SetActive(false);
            _hidMenu = true;
            Plugin.Seldom("[column] bottom game menu hidden");
        }

        private static LeftBottomMenuScript Find()
        {
            try
            {
                if (_menu != null) return _menu;
                if (!Slow(ref _next)) return null;
                var view = BaseLocationView.GetInstance();
                if (view != null && view.LeftBottomMenuScript != null) _menu = view.LeftBottomMenuScript;
                if (_menu == null) _menu = UnityEngine.Object.FindObjectOfType<LeftBottomMenuScript>();
                return _menu;
            }
            catch { return null; }
        }

        internal static Sprite MenuSprite(string field)
        {
            try
            {
                var menu = Find();
                if (menu == null) return null;
                var button = AccessTools.Field(typeof(LeftBottomMenuScript), field)?.GetValue(menu) as UnityEngine.UI.Button;
                if (button == null) return null;
                var image = button.targetGraphic as UnityEngine.UI.Image;
                if (image == null) image = button.GetComponent<UnityEngine.UI.Image>();
                return image != null ? image.sprite : null;
            }
            catch { return null; }
        }

        private static void Top()
        {
            bool hide = On;
            if (_top != null) { Cover(_top, hide); return; }
            if (!Slow(ref _look)) return;
            foreach (var view in UnityEngine.Object.FindObjectsOfType<TopPanelView>())
            {
                if (view == null) continue;
                if (_top != view) { _top = view; _block = null; }
                Cover(view, hide);
            }
        }

        private static void Cover(TopPanelView view, bool hide)
        {
            var block = _block != null && _block.transform.IsChildOf(view.transform) ? _block : Block(view);
            if (block == null) return;
            _block = block;
            if (block.activeSelf == !hide) return;
            block.SetActive(!hide);
            _hidBlock = hide;
            Plugin.Seldom("[column] top character block " + (hide ? "hidden" : "restored"));
        }

        private static GameObject Block(TopPanelView view)
        {
            try
            {
                var avatar = AccessTools.Field(typeof(TopPanelView), "AvatarImage")?.GetValue(view) as Component;
                if (avatar == null) return null;

                var root = view.transform;
                var node = avatar.transform;
                GameObject best = null;
                while (node != null)
                {
                    if (node.GetComponentInChildren<UserCurrencyPanel>(true) != null) break;
                    best = node.gameObject;
                    if (node == root) break;
                    node = node.parent;
                }
                return best;
            }
            catch (Exception e) { Plugin.Caught("[column] character block: " + e.Message); return null; }
        }
    }

    [HarmonyPatch(typeof(TopPanelView), "Start")]
    internal static class LeftColumnTopPatch
    {
        private static void Postfix(TopPanelView __instance)
        {
            try { LeftColumn.Meet(__instance); }
            catch (Exception e) { Plugin.Caught("[column] top panel: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(LeftBottomMenuScript), "Awake")]
    internal static class LeftColumnMenuPatch
    {
        private static void Postfix(LeftBottomMenuScript __instance) => LeftColumn.Meet(__instance);
    }

    [HarmonyPatch(typeof(LeftBottomMenuScript), "Show")]
    internal static class LeftColumnShowPatch
    {
        private static void Postfix(LeftBottomMenuScript __instance) => LeftColumn.Squash(__instance);
    }
}
