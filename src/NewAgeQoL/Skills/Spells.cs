using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class Spells
    {
        private const int BookTab = 4;
        private const float Patience = 3f;

        private static bool _solo;

        internal static void Open()
        {
            try
            {
                var ctrl = Controllers.Get<UserMenuController>();
                if (ctrl == null) { Journal.Trace("[spellbook] character menu not found"); return; }
                if (ctrl.IsWindowOpened)
                {
                    bool ours = _solo;
                    Shut();
                    if (ours) return;
                    if (ctrl.IsWindowOpened) { Journal.Trace("[spellbook] menu window did not close"); return; }
                }
                _solo = true;
                ctrl.Open(UserMenuController.ETabs.SpellBook);
                if (Mod.Instance != null) Mod.Instance.StartCoroutine(Bare(ctrl));
            }
            catch (Exception e) { _solo = false; Journal.Warn("[spellbook] open: " + e.Message); }
        }

        internal static void Forget()
        {
            _solo = false;
        }

        internal static void Menu(UserMenuController.ETabs tab)
        {
            try
            {
                var ctrl = Controllers.Get<UserMenuController>();
                if (ctrl == null) return;
                if (ctrl.IsWindowOpened)
                {
                    bool same = !_solo && Current(ctrl) == (int)tab;
                    Shut();
                    if (same || ctrl.IsWindowOpened) return;
                }
                ctrl.Open(tab);
            }
            catch (Exception e) { Journal.Warn("[menu] open tab " + tab + ": " + e.Message); }
        }

        private static int Current(UserMenuController ctrl)
        {
            try
            {
                var panel = ctrl.MainPanel;
                var tabs = panel != null ? panel.TabPanel : null;
                return tabs != null && tabs.SelectedItem != null ? tabs.SelectedItem.Id : -1;
            }
            catch { return -1; }
        }

        private static IEnumerator Bare(UserMenuController ctrl)
        {
            for (int wait = 0; wait < 30; wait++)
            {
                yield return null;
                if (!_solo || ctrl == null || !ctrl.IsWindowOpened) yield break;
                var panel = ctrl.MainPanel;
                if (panel == null) continue;
                var tabs = panel.TabPanel;
                var buttons = tabs != null
                    ? tabs._tabButtons
                    : null;
                if (tabs == null || tabs.Items == null || buttons == null || buttons.Count == 0) continue;

                if (tabs.SelectedItem == null || tabs.SelectedItem.Id != BookTab) tabs.SetSelectedTabByTabId(BookTab);
                int hidden = 0;
                foreach (var button in buttons)
                {
                    if (button == null || !button.gameObject.activeSelf) continue;
                    button.gameObject.SetActive(false);
                    hidden++;
                }
                foreach (var arrow in tabs.GetComponentsInChildren<TabScrollButton>(true))
                    if (arrow != null && arrow.gameObject.activeSelf) { arrow.gameObject.SetActive(false); hidden++; }
                Journal.Trace("[spellbook] tab bar removed, hidden " + hidden);
                yield break;
            }
            Journal.Trace("[spellbook] tabs not found, leaving as is");
        }

        internal static bool Pick(int spellId)
        {
            if (spellId <= 0 || !GameState.InCombat()) return false;
            try
            {
                Shut();
                if (SkillList.UseSpell(spellId))
                {
                    Journal.Trace("[spellbook] spell " + spellId + " armed via the skills bar, pick the target with the mouse");
                    return true;
                }
                var ctrl = Controllers.Get<CombatButtonsController>();
                if (ctrl == null) { Journal.Trace("[spellbook] nothing to select the spell with"); return true; }
                ctrl.ActivateSpellButtonHandler(spellId);
                Journal.Trace("[spellbook] spell " + spellId + " selected");
                return true;
            }
            catch (Exception e) { Journal.Warn("[spellbook] spell select: " + e.Message); return true; }
        }

        private static UserMenuSpellBookPanelContent Book(object resolver)
        {
            return ((UserMenuSpellBookPanelContentResolver)resolver)._panelContent;
        }

        internal static void Veil(object resolver)
        {
            try
            {
                var panel = Book(resolver);
                if (panel == null) return;
                var go = panel.GoTabContentGrid;
                if (go == null) { Journal.Trace("[spellbook] spell grid not found, not hiding placeholders"); return; }
                var veil = go.GetComponent<CanvasGroup>();
                if (veil == null) veil = go.AddComponent<CanvasGroup>();
                veil.alpha = 0f;
                veil.blocksRaycasts = false;
                if (Mod.Instance != null) Mod.Instance.StartCoroutine(Unveil(panel, go, veil));
                else { veil.alpha = 1f; veil.blocksRaycasts = true; }
            }
            catch (Exception e) { Journal.Caught("[spellbook] hide placeholders: " + e.Message); }
        }

        private static IEnumerator Unveil(UserMenuSpellBookPanelContent panel, GameObject go, CanvasGroup veil)
        {
            float until = Time.unscaledTime + Patience;
            var grid = go.GetComponent<Grid<UserMenuSpellBookPanelContentDto>>();
            bool late = false;
            while (true)
            {
                yield return null;
                if (veil == null || panel == null) yield break;
                if (Time.unscaledTime >= until) { late = true; break; }
                if (panel.TabContent == null) continue;
                if (grid == null) break;
                bool pending = grid._needResetScroll;
                bool ready = grid._itemsRecreated;
                if (!pending && ready) break;
            }
            yield return null;
            if (veil == null) yield break;
            veil.alpha = 1f;
            veil.blocksRaycasts = true;
            Journal.Trace(late ? "[spellbook] spell list did not arrive in time, showing as is" : "[spellbook] spell list laid out, showing");
        }

        internal static void Trim(object resolver)
        {
            try
            {
                if (!GameState.InCombat()) return;
                var panel = Book(resolver);
                if (panel == null) { Journal.Trace("[spellbook] book panel not found, dodges stay"); return; }

                var toggle = Grab<Toggle>(panel, "DodgesToggle");
                var image = Grab<Image>(panel, "DodgesImage");
                var label = Grab<Text>(panel, "DodgesLabelText");
                var row = toggle != null ? toggle.gameObject : null;
                if (row == null && image != null) row = Owner(image.transform);
                if (row == null && label != null) row = Owner(label.transform);
                if (row == null) { Journal.Trace("[spellbook] dodges entry not found"); return; }

                if (panel.CurrentButton == UserMenuSpellBookPanelContentResolver.EUserMenuSpellBookSelectionButton.DODGES)
                    panel.CurrentButton = UserMenuSpellBookPanelContentResolver.EUserMenuSpellBookSelectionButton.SPELL_SCHOOL_WHITE;

                row.SetActive(false);
                if (image != null) Tuck(image.transform, row.transform);
                if (label != null) Tuck(label.transform, row.transform);
                Journal.Trace("[spellbook] dodges entry removed, in combat the book has spells only");
            }
            catch (Exception e) { Journal.Caught("[spellbook] dodges: " + e.Message); }
        }

        private static T Grab<T>(UserMenuSpellBookPanelContent panel, string name) where T : Component
        {
            return AccessTools.Field(typeof(UserMenuSpellBookPanelContent), name)?.GetValue(panel) as T;
        }

        private static GameObject Owner(Transform one)
        {
            return one.parent != null ? one.parent.gameObject : one.gameObject;
        }

        private static void Tuck(Transform one, Transform row)
        {
            for (var step = one; step != null; step = step.parent)
                if (step == row) return;
            if (one.gameObject.activeSelf) one.gameObject.SetActive(false);
        }

        private static void Shut()
        {
            try
            {
                _solo = false;
                var ctrl = Controllers.Get<UserMenuController>();
                if (ctrl == null || !ctrl.IsWindowOpened) return;
                AccessTools.Method(typeof(UserMenuController), "CloseWindow")?.Invoke(ctrl, null);
            }
            catch (Exception e) { Journal.Caught("[spellbook] close: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(UserMenuSpellBookPanelContentResolver), nameof(UserMenuSpellBookPanelContentResolver.InternalActivatePanel))]
    internal static class SpellsPanelPatch
    {
        private static void Postfix(object __instance, bool __result)
        {
            if (!__result) return;
            try { Spells.Veil(__instance); }
            catch (System.Exception slip) { Journal.Slip("[Spells]", slip); }
            try { Spells.Trim(__instance); }
            catch (System.Exception slip) { Journal.Slip("[Spells]", slip); }
        }
    }

    [HarmonyPatch(typeof(UserMenuSpellBookPanelContentResolver), nameof(UserMenuSpellBookPanelContentResolver.OnItemClick))]
    internal static class SpellsClickPatch
    {
        private static bool Prefix(IItemRenderer<UserMenuSpellBookPanelContentDto> itemRenderer)
        {
            try
            {
                var data = itemRenderer != null ? itemRenderer.Data : null;
                if (data == null) return true;
                if (data.ContentType == UserMenuSpellBookPanelContentResolver.EUserMenuSpellBookSelectionButton.DODGES) return true;
                return !Spells.Pick(data.Id);
            }
            catch (Exception e) { Journal.Caught("[spellbook] click: " + e.Message); return true; }
        }
    }

    internal sealed class SpellBookDim : MonoBehaviour
    {
        private UserMenuSpellBookItemRenderer _cell;
        private CanvasGroup _veil;
        private float _at;
        private Text _odds;
        private int _told = -1;

        private static readonly Color Plain = new Color32(74, 52, 28, 255);
        private static readonly Color Worse = new Color32(168, 24, 16, 255);
        private static readonly Color Better = new Color32(30, 104, 34, 255);

        internal void Fresh()
        {
            _at = 0f;
        }

        private void Odds(UserMenuSpellBookPanelContentDto data)
        {
            int chance = 0, sway = 0;
            bool show = data != null
                        && data.ContentType != UserMenuSpellBookPanelContentResolver.EUserMenuSpellBookSelectionButton.DODGES
                        && SkillList.Cast(data.Id, out chance, out sway);
            if (show)
            {
                var cover = transform.parent != null ? transform.parent.GetComponentInParent<CanvasGroup>() : null;
                if (cover != null && cover.alpha < 1f) { show = false; _at = 0f; }
            }
            if (_odds == null)
            {
                if (!show) return;
                _odds = Ui.Label(transform, "", 16, FontStyle.Bold, Plain);
                _odds.alignment = TextAnchor.LowerLeft;
                _odds.horizontalOverflow = HorizontalWrapMode.Overflow;
                _odds.verticalOverflow = VerticalWrapMode.Overflow;
                _odds.raycastTarget = false;
                Ui.Place(_odds.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(98f, 8f), new Vector2(-8f, 28f));
                _odds.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            }
            if (_odds.enabled != show) _odds.enabled = show;
            if (!show) return;
            if (_told != chance)
            {
                _told = chance;
                _odds.text = Lang.F("шанс каста {0}%", chance);
            }
            var tint = sway < 0 ? Worse : sway > 0 ? Better : Plain;
            if (_odds.color != tint) _odds.color = tint;
        }

        private void Update()
        {
            if (Time.unscaledTime < _at) return;
            _at = Time.unscaledTime + 0.25f;
            if (_cell == null) _cell = GetComponent<UserMenuSpellBookItemRenderer>();
            var data = _cell != null ? _cell.Data : null;
            try { Odds(data); }
            catch (Exception e) { Journal.Slip("[Spells]", e); }
            bool ready = data == null
                         || data.ContentType == UserMenuSpellBookPanelContentResolver.EUserMenuSpellBookSelectionButton.DODGES
                         || SkillList.SpellReady(data.Id);
            if (_veil == null)
            {
                if (ready) return;
                _veil = gameObject.AddComponent<CanvasGroup>();
            }
            float want = ready ? 1f : 0.4f;
            if (_veil.alpha != want) _veil.alpha = want;
        }
    }

    [HarmonyPatch(typeof(UserMenuSpellBookItemRenderer), nameof(UserMenuSpellBookItemRenderer.Data), MethodType.Setter)]
    internal static class SpellBookDimPatch
    {
        private static void Postfix(UserMenuSpellBookItemRenderer __instance)
        {
            try
            {
                if (__instance == null) return;
                var dim = __instance.GetComponent<SpellBookDim>();
                if (dim == null) dim = __instance.gameObject.AddComponent<SpellBookDim>();
                dim.Fresh();
            }
            catch (System.Exception slip) { Journal.Slip("[Spells]", slip); }
        }
    }

    [HarmonyPatch(typeof(UserMenuController), "CloseWindow")]
    internal static class SpellsShutPatch
    {
        private static void Postfix()
        {
            try { Spells.Forget(); }
            catch (System.Exception slip) { Journal.Slip("[Spells]", slip); }
        }
    }
}
