using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Hotkeys
    {
        private static void Ready()
        {
            if (_parsed && Time.unscaledTime - _listAt < 2f) return;
            _listAt = Time.unscaledTime;
            _parsed = true;
            Live.Clear();
            foreach (var act in All())
            {
                var key = KeyOf(Of(act.Key));
                if (key != KeyCode.None) Live.Add(new KeyValuePair<KeyCode, Act>(key, act));
            }
        }

        internal static void Tick()
        {
            try
            {
                Mute();
                Learn();
                AskMasteries();
                CaptureTick();
                if (Capturing || Time.unscaledTime < _hushUntil) return;
                if (!SideButtons.InWorld()) return;
                if (!Input.anyKeyDown) return;
                bool typing = Typing();
                Ready();
                if (Live.Count == 0) return;

                foreach (KeyCode key in Keys())
                {
                    if (!Input.GetKeyDown(key)) continue;
                    if (Fire(key, typing)) return;
                }
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] " + e.Message); }
        }

        private static bool Fire(KeyCode key, bool typing)
        {
            bool fight = SideButtons.InCombat();
            bool safe = key == KeyCode.Tab || (key >= KeyCode.F1 && key <= KeyCode.F15);
            Act pick = null;
            foreach (var pair in Live)
            {
                if (pair.Key != key) continue;
                if (typing && !safe) continue;
                if (Fighty(pair.Value.Key) == fight) { pick = pair.Value; break; }
                if (pick == null) pick = pair.Value;
            }
            if (pick == null) return false;
            Run(pick);
            return true;
        }

        private static void Run(Act act)
        {
            if (act == null || act.Do == null) return;
            Plugin.Trace("[hotkeys] " + act.Title + " (" + act.Key + ")");
            try { act.Do(); }
            catch (Exception e) { Plugin.Warn("[hotkeys] " + act.Title + ": " + e.Message); }
        }

        private static KeyCode[] Keys()
        {
            if (_keys != null) return _keys;
            var list = new List<KeyCode>();
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6) continue;
                if (key == KeyCode.None) continue;
                list.Add(key);
            }
            _keys = list.ToArray();
            return _keys;
        }

        private static bool Typing()
        {
            try
            {
                if (ChatDock.Typing) return true;
                var system = EventSystem.current;
                var picked = system != null ? system.currentSelectedGameObject : null;
                return picked != null && (picked.GetComponent<InputField>() != null || picked.GetComponent<TMPro.TMP_InputField>() != null);
            }
            catch { return false; }
        }

        internal static bool Capturing => _capKey != null;

        internal static void Begin(string key, Text label)
        {
            if (Capturing) Stop();
            _capKey = key;
            _capText = label;
            _capMsgUntil = 0f;
            if (_capText != null)
            {
                _capHome = _capText.color;
                _capText.text = Lang.T("жми клавишу…");
            }
        }

        internal static void Stop()
        {
            if (_capText != null)
            {
                _capText.color = _capHome;
                if (_capKey != null) _capText.text = Text(Of(_capKey));
            }
            _capKey = null;
            _capText = null;
            _capMsgUntil = 0f;
        }

        private static void Keep(string binding)
        {
            string busy = Taken(binding, _capKey, true);
            if (busy != null)
            {
                if (_capText != null)
                {
                    _capText.color = new Color32(255, 120, 100, 255);
                    _capText.text = Lang.F("занято: {0}", busy);
                }
                _capMsgUntil = Time.unscaledTime + 2f;
                return;
            }
            Set(_capKey, binding);
            _hushUntil = Time.unscaledTime + 0.4f;
            Stop();
        }

        private static void CaptureTick()
        {
            if (!Capturing) return;
            if (_capMsgUntil > 0f)
            {
                if (Time.unscaledTime < _capMsgUntil) return;
                Stop();
                return;
            }
            if (!Input.anyKeyDown) return;

            foreach (KeyCode key in Keys())
            {
                if (!Input.GetKeyDown(key)) continue;
                if (key == KeyCode.Escape) { Stop(); return; }
                if (key == KeyCode.Delete || key == KeyCode.Backspace)
                {
                    Set(_capKey, "");
                    Stop();
                    return;
                }
                Keep(key.ToString());
                return;
            }
        }

        private static void Mute()
        {
            if (Time.unscaledTime < _muteAt) return;
            _muteAt = Time.unscaledTime + 2f;
            try
            {
                var dispatcher = HotkeyDispatcher.Instance;
                var entries = dispatcher != null ? dispatcher.HotkeyEntries : null;
                if (entries == null) return;
                int off = 0;
                foreach (var entry in entries)
                {
                    if (entry == null || entry.KeyCode == KeyCode.None) continue;
                    entry.KeyCode = KeyCode.None;
                    off++;
                }
                if (off > 0) Plugin.Trace("[hotkeys] game keys removed: " + off);
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] game keys: " + e.Message); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(StandaloneInputModule), "SendSubmitEventToSelectedObject")]
    internal static class SubmitOffPatch
    {
        private static bool _told;

        private static bool Prefix(StandaloneInputModule __instance, ref bool __result)
        {
            try
            {
                var system = EventSystem.current;
                var picked = system != null ? system.currentSelectedGameObject : null;
                if (picked == null) return true;
                if (picked.GetComponent<InputField>() != null || picked.GetComponent<TMPro.TMP_InputField>() != null) return true;
                __result = false;
                var input = __instance.input;
                if (input == null) return false;
                if (input.GetButtonDown(__instance.submitButton) && !_told)
                {
                    _told = true;
                    Plugin.Trace("[hotkeys] Space and Enter do not press the selected button '" + picked.name + "', keys work only via the mod list");
                }
                if (input.GetButtonDown(__instance.cancelButton))
                {
                    var data = new BaseEventData(system);
                    ExecuteEvents.Execute(picked, data, ExecuteEvents.cancelHandler);
                    __result = data.used;
                }
                return false;
            }
            catch (Exception e)
            {
                Plugin.Caught("[hotkeys] selected button: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(ButtonHotkeyHandler), "Update")]
    internal static class ButtonKeysOffPatch
    {
        private static bool Prefix() => false;
    }

    [HarmonyLib.HarmonyPatch(typeof(ButtonHotkeyHandler), "GetHotkeyCaption")]
    internal static class ButtonKeysBlankPatch
    {
        private static bool Prefix(ref string __result)
        {
            __result = "";
            return false;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SetupDialog), "Start")]
    internal static class HotkeysBeforeLoginPatch
    {
        private static readonly string[] Parts = { "HotkeysGroup", "HotkeysCaptionText", "HotkeysButton" };

        private static void Postfix(SetupDialog __instance)
        {
            if (SideButtons.InWorld()) return;
            try
            {
                foreach (string name in Parts)
                {
                    var value = HarmonyLib.AccessTools.Field(typeof(SetupDialog), name)?.GetValue(__instance);
                    var go = value as GameObject ?? (value as Component)?.gameObject;
                    if (go != null) go.SetActive(false);
                }
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] settings before login: " + e.Message); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SetupDialog), "Start")]
    internal static class HotkeysCaptionPatch
    {
        private static void Postfix(SetupDialog __instance)
        {
            try
            {
                var head = HarmonyLib.AccessTools.Field(typeof(SetupDialog), "HotkeysCaptionText")?.GetValue(__instance) as UnityEngine.UI.Text;
                var caption = HarmonyLib.AccessTools.Field(typeof(SetupDialog), "HotkeysButtonCaption")?.GetValue(__instance) as UnityEngine.UI.Text;
                if (head == null || caption == null) return;
                head.gameObject.SetActive(false);
                caption.text = Lang.T("Горячие клавиши");
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] settings caption: " + e.Message); }
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SetupDialogController), "OnHotkeysButtonClick")]
    internal static class HotkeysButtonPatch
    {
        private static bool Prefix()
        {
            if (!SideButtons.InWorld()) return true;
            try { Settings.ToggleHotkeys(); return false; }
            catch (Exception e) { Plugin.Fault("[hotkeys] window: " + e.Message); return true; }
        }
    }
}
