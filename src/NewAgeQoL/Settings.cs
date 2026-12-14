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
        private static GameObject _win;
        private static readonly Dictionary<object, Action> _undo = new Dictionary<object, Action>();

        private abstract class RowDef { internal string Title; internal ConfigEntryBase Entry; }

        private sealed class Header : RowDef { }

        private sealed class BoolRow : RowDef { internal ConfigEntry<bool> Cfg; }

        private sealed class SliderRow : RowDef { internal ConfigEntry<float> Cfg; internal float Min; internal float Max; internal Action<float> OnChange; internal float? Mark; }

        private sealed class KeyRow : RowDef { internal ConfigEntry<string> Cfg; }

        private sealed class HotRow : RowDef { internal string Key; }

        private sealed class ActionRow : RowDef { internal string ButtonText; internal Action Do; internal Func<string> TitleNow; internal Func<string> ButtonNow; internal Func<bool> LitNow; }

        private sealed class CycleRow : RowDef { internal ConfigEntry<int> Cfg; internal Func<int, string> Name; internal int Count; }

        private static readonly List<(Text label, Text value, ActionRow row)> Lives = new List<(Text, Text, ActionRow)>();

        private sealed class PickRow : RowDef { internal ConfigEntry<string> ByName; internal ConfigEntry<int> ById; internal System.Func<string> Display; }

        private sealed class ColorRow : RowDef { internal ChatColors.Kind Kind; }

        private sealed class ValueRow : RowDef
        {
            internal Func<string> Get;
            internal Action<string> Set;
            internal Action Reset;
            internal Action Remember;
        }

        internal static List<KeyValuePair<string, ConfigEntryBase>> Shared()
        {
            var list = new List<KeyValuePair<string, ConfigEntryBase>>();
            bool keys = _keysMode;
            _keysMode = false;
            try
            {
                foreach (var row in Rows())
                    if (row != null && row.Entry != null && !string.IsNullOrEmpty(row.Title))
                        list.Add(new KeyValuePair<string, ConfigEntryBase>(row.Title, row.Entry));
            }
            finally { _keysMode = keys; }
            return list;
        }

        private static List<RowDef> Rows()
        {
            if (_keysMode) return KeyRows();

            var rows = new List<RowDef>
            {
                new Header { Title = Lang.T("Мод") },
                new ActionRow { Title = UpdateTitle(), ButtonText = UpdateButton(), Do = Changelog.Toggle, TitleNow = UpdateTitle, ButtonNow = UpdateButton, LitNow = () => UpdateMarks.Waiting },
                A(Lang.T("Выключить мод и вернуть обычный клиент (после перезапуска игры)"), Lang.T("Выключить"), ModSwitch.AskOff),
                AssetSync.Pending
                    ? A(Lang.F("Не скачаны локации мода: {0} — {1} МБ", AssetSync.Places, AssetSync.PendingSize), Lang.T("Скачать"), AssetSync.Retry)
                    : null,
                B(Lang.T("Новые локации и экран загрузки мода"), Plugin.CfgNewPlaces),
                B(Lang.T("Новые 3D-арены в боях"), Plugin.CfgNewArenas),
                B(Lang.T("Отправлять разработчику настройки мода"), Plugin.CfgSharePrefs),

                new Header { Title = Lang.T("Перенос настроек") },
                A(Lang.T("Сохранить в файл настройки, «Добычу», манекены, корзину крафта и заметки"), Lang.T("Экспорт"), Backup.Export),
                A(Lang.T("Загрузить из файла: меняется только то, что в нём есть"), Lang.T("Импорт"), Backup.Import),
                new Header { Title = Lang.T("Кнопки") },
                B(Lang.T(NuarmarRush.Title), NuarmarRush.Enabled()),
                B(Lang.T(DozenRush.Title), DozenRush.Enabled()),
                Artifacts.Pending > 0
                    ? A(Lang.F("Ждут возврата: {0}", Artifacts.Pending), Lang.T("Забыть"), Artifacts.ForgetStash)
                    : null,

                new Header { Title = Lang.T("Банки") },
                Sl(Lang.T("Размер панели банок в бою"), Plugin.CfgPotionScale, 0.7f, 1.6f),

                new Header { Title = Lang.T("Бой") },
                B(Lang.T("Контрприём на себя в первой фазе"), Plugin.CfgCounterAuto),
                B(Lang.T("Кнопка блока рядом с ударом"), Plugin.CfgBlockButton),


                new Header { Title = Lang.T("Звуки и уведомления") },
                Sl(Lang.T("Громкость звуков боя"), Plugin.CfgSoundVolume, 0f, 1f, v => Sounds.Sample(false)),
                Sl(Lang.T("Громкость звука привата"), Plugin.CfgPmVolume, 0f, 1f, v => Sounds.Sample(true)),
                Sl(Lang.T("Громкость музыки боя"), Plugin.CfgMusicVolume, 0f, 1f),
                B(Lang.T("Мигать значком на панели задач"), Plugin.CfgTaskbarBlink),
                B(Lang.T("Уведомления Windows, когда игра не в фокусе"), Plugin.CfgDesktopToasts),
                A(Lang.T("Авторы музыки боя"), Lang.T("Показать"), () => Notice.Show(Lang.T("Музыка боя: Cold Stone Reverb, Procession of Ashes, Heartbeat Groove, Pulse of the Void, Menacing Waltz, Stone Room Reverb, Dripping in the Dark, The Viol's Warning. Треки сделал автор мода."), 10f)),

                new Header { Title = "" },
            };
            if (FlashLook.Fight)
            {
                rows.InsertRange(rows.Count - 1, new List<RowDef>
                {
                    new Header { Title = Lang.T("Внешний вид") },
                    A(Lang.T("Кэш вещей Flash, как у нового игрока"), Lang.T("Сбросить"), () => Notice.Show(FlashLook.ResetCache() ?? Lang.T("Кэш вещей Flash сбросить не удалось"), 6f)),
                });
            }
            int sounds = rows.FindIndex(r => r is Header && r.Title == Lang.T("Звуки и уведомления"));
            var chat = ChatSize();
            chat.AddRange(Tints());
            rows.InsertRange(sounds >= 0 ? sounds : rows.Count - 1, chat);
            rows.RemoveAll(r => r == null);
            return rows;
        }

        private static List<RowDef> Tints()
        {
            var rows = new List<RowDef>
            {
                new Header { Title = Lang.T("Цвета чата") },
                new ActionRow
                {
                    Title = Lang.T("Цвета по видам сообщений"),
                    ButtonText = TintsButton(),
                    Do = ToggleTints,
                    TitleNow = () => Lang.T("Цвета по видам сообщений"),
                    ButtonNow = TintsButton,
                },
            };
            foreach (var kind in ChatColors.All)
                if (kind.Cfg != null) rows.Add(new ColorRow { Title = Lang.T(kind.Title), Kind = kind });
            return rows;
        }

        private static bool _tintsOpen;
        private static readonly List<GameObject> TintRows = new List<GameObject>();

        private static string TintsButton() => _tintsOpen ? Lang.T("Скрыть") : Lang.T("Показать");

        private static void ToggleTints()
        {
            _tintsOpen = !_tintsOpen;
            Transform list = null;
            foreach (var go in TintRows)
            {
                if (go == null) continue;
                go.SetActive(_tintsOpen);
                list = go.transform.parent;
            }
            if (list is RectTransform rt) LayoutRebuilder.MarkLayoutForRebuild(rt);
        }

        private static List<RowDef> KeyRows()
        {
            var rows = new List<RowDef>();
            string group = null;
            foreach (var act in Hotkeys.All())
            {
                if (act.Group != group)
                {
                    group = act.Group;
                    rows.Add(new Header { Title = Lang.T(group) });
                }
                rows.Add(new HotRow { Title = act.Title, Key = act.Key });
            }
            rows.Add(new Header { Title = "" });
            return rows;
        }

        private static RowDef Pick(string title, ConfigEntry<string> byName, ConfigEntry<int> byId)
        {
            if (byName == null || byId == null) return null;
            return new PickRow
            {
                Title = title,
                ByName = byName,
                ById = byId,
                Display = () =>
                {
                    if (!string.IsNullOrEmpty(byName.Value)) return byName.Value;
                    if (byId.Value > 0) { var n = Flasks.DisplayName(byId.Value); return n ?? byId.Value.ToString(); }
                    return Lang.T("— выбрать —");
                },
            };
        }

        private static RowDef B(string title, ConfigEntry<bool> cfg) =>
            cfg == null ? null : new BoolRow { Title = title, Cfg = cfg, Entry = cfg };

        private static RowDef Sl(string title, ConfigEntry<float> cfg, float min, float max, Action<float> onChange = null) =>
            cfg == null ? null : new SliderRow { Title = title, Cfg = cfg, Entry = cfg, Min = min, Max = max, OnChange = onChange };

        private static RowDef S(string title, ConfigEntry<string> cfg) =>
            cfg == null ? null : new ValueRow
            {
                Title = title,
                Get = () => cfg.Value ?? "",
                Set = v => cfg.Value = (v ?? "").Trim(),
                Remember = () => Remember(cfg),
                Reset = () => cfg.Value = (string)cfg.DefaultValue,
            };

        private static string UpdateTitle()
        {
            if (Updater.State == Updater.Stage.Done) return Updater.Message;
            string head = Lang.F("Версия мода {0}", Plugin.Version);
            return Updater.State == Updater.Stage.Idle ? head : head + " · " + Updater.Message;
        }

        private static string UpdateButton()
        {
            switch (Updater.State)
            {
                case Updater.Stage.Checking: return Lang.T("Проверяю…");
                case Updater.Stage.Downloading: return Lang.T("Качаю…");
                case Updater.Stage.Done: return Lang.T("Готово");
                default: return Updater.CanUpdate ? Lang.T("Обновить") : Lang.T("Что нового");
            }
        }

        private static void Relive()
        {
            foreach (var (label, value, row) in Lives)
            {
                if (label != null) { string t = row.TitleNow(); if (label.text != t) label.text = t; }
                if (value != null) { string b = row.ButtonNow(); if (value.text != b) value.text = b; }
                if (row.LitNow != null && label != null && value != null) RowLight.Set(label, value, row.LitNow());
            }
        }

        private static RowDef A(string title, string buttonText, Action act) =>
            new ActionRow { Title = title, ButtonText = buttonText, Do = act };

        private static RowDef K(string title, ConfigEntry<string> cfg) =>
            cfg == null ? null : new KeyRow { Title = title, Cfg = cfg };

        private static RowDef I(string title, ConfigEntry<int> cfg, int min = int.MinValue, int max = int.MaxValue) =>
            cfg == null ? null : new ValueRow
            {
                Title = title,
                Entry = cfg,
                Get = () => cfg.Value.ToString(),
                Set = v => { if (int.TryParse(v.Trim(), out int n)) cfg.Value = Mathf.Clamp(n, min, max); },
                Remember = () => Remember(cfg),
                Reset = () => cfg.Value = (int)cfg.DefaultValue,
            };

        private static RowDef F(string title, ConfigEntry<float> cfg) =>
            cfg == null ? null : new ValueRow
            {
                Title = title,
                Entry = cfg,
                Get = () => cfg.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Set = v =>
                {
                    if (float.TryParse(v.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float,
                                       System.Globalization.CultureInfo.InvariantCulture, out float n)) cfg.Value = n;
                },
                Remember = () => Remember(cfg),
                Reset = () => cfg.Value = (float)cfg.DefaultValue,
            };


        private static bool _keysMode;

        internal static void Toggle()
        {
            if (_win != null) { Close(); return; }
            _keysMode = false;
            try { Open(); }
            catch (Exception e) { Plugin.Fault("[settings] window did not open: " + e); Close(); }
        }

        internal static void ToggleHotkeys()
        {
            if (_win != null) { Close(); return; }
            _keysMode = true;
            try { Open(); }
            catch (Exception e) { Plugin.Fault("[hotkeys] window did not open: " + e); Close(); }
        }

        internal static bool IsOpen => _win != null;

        internal static void Close() => Close(revert: false);

        internal static void Close(bool revert)
        {
            if (Capturing) { _capCfg = null; _capBg = null; _capText = null; _capBtn = null; _capMsgUntil = 0f; }
            if (Hotkeys.Capturing) Hotkeys.Stop();
            Changelog.Close();
            ChatColors.Close();
            if (revert) foreach (var u in _undo.Values) { try { u(); } catch (Exception e) { Plugin.Caught("[settings] revert: " + e.Message); } }
            if (_win != null) UnityEngine.Object.Destroy(_win);
            if (_ownCanvas != null)
            {
                try { CanvasFactory.ReleaseCanvas(ECanvasType.ModalWindow, _ownCanvas); }
                catch { UnityEngine.Object.Destroy(_ownCanvas); }
            }
            _ownCanvas = null;
            _win = null;
            _frame = null;
            _canvas = null;
            _undo.Clear();
            Lives.Clear();
            TintRows.Clear();
            _sample = null;
            _sampleRow = null;
        }

        private static void Remember<T>(ConfigEntry<T> cfg)
        {
            if (cfg == null || _undo.ContainsKey(cfg)) return;
            T old = cfg.Value;
            _undo[cfg] = () => cfg.Value = old;
        }

        internal static void Keep(object cfg)
        {
            if (cfg != null) _undo.Remove(cfg);
        }

        private static void Open()
        {
            OpenOwn();
        }

        private static GameObject _ownCanvas;
        private static RectTransform _body;
        private static RectTransform _area;
        private static RectTransform[] _columns;
        private static Vector2 _fitSize = new Vector2(-1f, -1f);
        private static float _fitAt;

        private const float MostW = 1640f;
        private const float MostH = 980f;
        private const float Margin = 40f;
        private const float RowH = 30f;
        private const float HeadH = 26f;
        private const float CtrlW = 138f;
        private const float CtrlH = 24f;
        private const float Gutter = 14f;
        private const float BottomH = 58f;
        private const float TopH = 52f;

        internal static bool EscapeClose()
        {
            if (_win == null) return false;
            Close(revert: false);
            return true;
        }

        private static RectTransform _frame;
        private static Canvas _canvas;

        private static ConfigEntry<string> _capCfg;
        private static Text _capText;
        private static Image _capBg;
        private static Button _capBtn;
        private static Color _capTextColor;
        private static Color _capBgColor;
        private static float _capMsgUntil;
    }

    [HarmonyPatch(typeof(SetupDialog), "Start")]
    public static class ModSettingsButtonPatch
    {
        private static void Postfix(SetupDialog __instance)
        {
            try
            {
                if (!SideButtons.InWorld()) return;
                var reset = AccessTools.Field(typeof(SetupDialog), "ResetChatButton")?.GetValue(__instance) as Button;
                if (reset == null) { Plugin.Warn("[settings] 'Reset chat position' button not found."); return; }

                var src = (RectTransform)reset.transform;
                var go = UnityEngine.Object.Instantiate(reset.gameObject, src.parent);
                Clones.StripHotkeys(go, reset.gameObject);
                go.name = "MvlSettingsButton";
                var rt = (RectTransform)go.transform;
                rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
                rt.sizeDelta = src.sizeDelta;
                rt.localScale = src.localScale;
                rt.anchoredPosition = src.anchoredPosition;

                foreach (var t in go.GetComponentsInChildren<Text>(true)) t.text = Lang.T("Настройки мода");

                var btn = go.GetComponent<Button>();
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => Settings.Toggle());

                Bug(__instance, btn);
                var caption = go.GetComponentInChildren<Text>(true);
                if (caption != null) go.AddComponent<UpdateCaption>().Init(caption);
            }
            catch (Exception e) { Plugin.Fault("[settings] button not added: " + e.Message); }
        }

        private static void Bug(SetupDialog dialog, Button sample)
        {
            try
            {
                var caption = AccessTools.Field(typeof(SetupDialog), "LanguageCaptionText")?.GetValue(dialog) as Text;
                if (caption == null) { Plugin.Warn("[settings] 'Language' caption not found, not placing the report button."); return; }
                var slot = caption.rectTransform;
                if (Unity3DHelper.FindInChild(slot.gameObject, "MvlReportButton") != null) return;

                dialog.StartCoroutine(Fit(dialog, sample, slot));

                var go = UnityEngine.Object.Instantiate(sample.gameObject, slot);
                Clones.StripHotkeys(go, sample.gameObject);
                go.name = "MvlReportButton";
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;

                foreach (var t in go.GetComponentsInChildren<Text>(true)) t.text = Lang.T("Сообщить об ошибке мода");
                caption.enabled = false;

                var press = go.GetComponent<Button>();
                press.onClick.RemoveAllListeners();
                press.onClick.AddListener(Report.Open);
                Plugin.Trace("[settings] report button placed where the 'Language' caption was");
            }
            catch (Exception e) { Plugin.Warn("[settings] report button: " + e.Message); }
        }

        private static IEnumerator Fit(SetupDialog dialog, Button sample, RectTransform slot)
        {
            for (int step = 0; step < 30; step++)
            {
                yield return null;
                if (Stretch(dialog, sample, slot)) yield break;
            }
            float want = sample != null ? ((RectTransform)sample.transform).rect.height : -1f;
            float was = slot != null ? slot.rect.height : -1f;
            Plugin.Warn("[settings] could not measure the report button height (sample " + want.ToString("0.#") + ", slot " + was.ToString("0.#") + "), the button stayed short.");
        }

        private static bool Stretch(SetupDialog dialog, Button sample, RectTransform slot)
        {
            try
            {
                if (dialog == null || sample == null || slot == null) return true;
                float want = ((RectTransform)sample.transform).rect.height;
                float was = slot.rect.height;
                if (want < 10f) return false;

                var home = slot.parent as RectTransform;
                var stack = home != null ? home.GetComponent<LayoutGroup>() : null;
                Plugin.Trace("[settings] 'Language' slot: parent " + (home != null ? home.name : "none")
                    + ", layout " + (stack != null ? stack.GetType().Name : "none")
                    + ", slot height " + was.ToString("0.#") + ", button " + want.ToString("0.#"));
                if (want <= was + 1f) return true;

                var fit = slot.GetComponent<LayoutElement>();
                if (fit == null) fit = slot.gameObject.AddComponent<LayoutElement>();
                fit.minHeight = want;
                fit.preferredHeight = want;
                fit.flexibleHeight = 0f;
                slot.sizeDelta = new Vector2(slot.sizeDelta.x, want);
                if (home != null) LayoutRebuilder.MarkLayoutForRebuild(home);
                Grow(dialog, want - Mathf.Max(was, 0f));
                return true;
            }
            catch (Exception e) { Plugin.Warn("[settings] report button height: " + e.Message); return true; }
        }

        private static void Grow(SetupDialog dialog, float by)
        {
            try
            {
                if (by <= 1f) return;
                var root = dialog.transform as RectTransform;
                if (root == null) return;
                var home = root.parent as RectTransform;
                if (home != null && home.GetComponent<LayoutGroup>() != null)
                {
                    Plugin.Trace("[settings] settings window is inside layout " + home.name + ", leaving height alone");
                    return;
                }
                root.sizeDelta = new Vector2(root.sizeDelta.x, root.sizeDelta.y + Mathf.Min(by, 60f));
                Plugin.Trace("[settings] game settings window grew by " + by + ", now " + root.sizeDelta.y);
            }
            catch (Exception e) { Plugin.Caught("[settings] settings window did not stretch: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(SetupDialog), "Start")]
    public static class ChatResetHidePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(SetupDialog __instance)
        {
            try
            {
                if (!SideButtons.InWorld()) return;
                var reset = AccessTools.Field(typeof(SetupDialog), "ResetChatButton")?.GetValue(__instance) as Button;
                if (reset == null) return;
                reset.gameObject.SetActive(false);
                Plugin.Trace("[settings] 'Reset chat position' button hidden: the mod chat is in its own place");
            }
            catch (Exception e) { Plugin.Caught("[settings] chat reset button: " + e.Message); }
        }
    }
}
