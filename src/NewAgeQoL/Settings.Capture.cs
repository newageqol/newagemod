using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Settings
    {
        internal static bool Capturing => _capCfg != null;

        private static string KeyName(string spec)
        {
            spec = (spec ?? "").Trim();
            return spec.Length > 0 ? spec : Lang.T("нет");
        }

        private static void StartCapture(ConfigEntry<string> cfg, Image bg, Text text, Button btn)
        {
            if (Capturing) return;
            _capCfg = cfg; _capBg = bg; _capText = text; _capBtn = btn;
            _capTextColor = text.color; _capBgColor = bg.color;
            _capMsgUntil = 0f;
            bg.color = Color.black;
            text.color = new Color32(255, 216, 134, 255);
            text.text = Lang.T("нажмите клавишу");
            if (btn != null) btn.interactable = false;
        }

        private static void StopCapture()
        {
            try
            {
                if (_capBg != null) _capBg.color = _capBgColor;
                if (_capText != null)
                {
                    _capText.color = _capTextColor;
                    _capText.text = KeyName(_capCfg != null ? _capCfg.Value : "");
                }
                if (_capBtn != null) _capBtn.interactable = true;
            }
            catch (System.Exception slip) { Plugin.Slip("[Settings.Capture]", slip); }
            _capCfg = null; _capBg = null; _capText = null; _capBtn = null; _capMsgUntil = 0f;
        }

        private static string TakenBy(KeyCode key)
        {
            return Hotkeys.Taken(key.ToString(), null);
        }

        private static void CaptureTick()
        {
            if (!Capturing) return;
            if (_capMsgUntil > 0f)
            {
                if (Time.unscaledTime < _capMsgUntil) return;
                StopCapture();
                return;
            }
            if (!Input.anyKeyDown) return;
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (key >= KeyCode.Mouse0 && key <= KeyCode.Mouse6) continue;
                if (!Input.GetKeyDown(key)) continue;
                if (key == KeyCode.Escape) { StopCapture(); return; }
                if (key == KeyCode.Delete || key == KeyCode.Backspace)
                {
                    _capCfg.Value = "";
                    StopCapture();
                    return;
                }
                string busy = TakenBy(key);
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
                _capCfg.Value = key.ToString();
                StopCapture();
                return;
            }
        }

        internal static void Tick()
        {
            CaptureTick();
            if (_win == null) return;
            Fit();
            Relive();
            Sample();
        }

        private static void SetSwitch(Text value, bool on)
        {
            if (value == null) return;
            value.text = on ? Lang.T("ВКЛ") : Lang.T("ВЫКЛ");
            value.color = on ? WardrobeLook.Good : WardrobeLook.Bad;
        }
    }

    [HarmonyPatch(typeof(HotkeyDispatcher), "Update")]
    public static class SettingsKeyCapturePatch
    {
        private static bool Prefix()
        {
            if (Settings.Capturing) return false;
            try
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (ChatColors.EscapeClose()) return false;
                    if (CraftCalc.EscapeClose() || KuCalc.EscapeClose() || Wardrobe.EscapeClose()) return false;
                    if (Smiles.EscapeClose()) return false;
                    if (FlaskPicker.EscapeClose()) return false;
                    if (TravelEdit.EscapeClose()) return false;
                    if (SkillList.EscapeClose()) return false;
                    if (ManikinChoice.EscapeClose()) return false;
                    if (ManikinPicker.EscapeClose()) return false;
                    if (Manikin.EscapeClose()) return false;
                    if (Changelog.EscapeClose()) return false;
                    if (Settings.EscapeClose()) return false;
                    if (Chaotic.EscapeClose()) return false;
                    if (Mail.EscapeClose()) return false;
                    if (Report.EscapeClose()) return false;
                    int modals = ModalDialogList.GetCount();
                    if (modals <= QuestWindow.Under && QuestWindow.EscapeClose()) return false;
                    if (modals <= HaulWindow.Under && HaulWindow.EscapeClose()) return false;
                    if (modals <= OnlineWindow.Under && OnlineWindow.EscapeClose()) return false;
                    if (modals <= EffectsWindow.Under && EffectsWindow.EscapeClose()) return false;
                    if (modals == 0 && WalkKeys.EscapeClose()) return false;
                }
            }
            catch (Exception e) { Plugin.Caught("[settings] escape: " + e.Message); }
            return true;
        }
    }
}
