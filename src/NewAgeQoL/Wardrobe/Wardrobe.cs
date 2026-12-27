using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using HarmonyLib;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Wardrobe
    {
        private const float PanelW = 1424f;
        private const float PanelH = 812f;
        private const float Head = 110f;
        private const float SideW = 440f;
        private const float StageW = 600f;
        private const float BodyH = 680f;
        private const float ResultW = 320f;
        private const float Cell = 76f;
        private const float Gap = 12f;
        private const float DollScale = 3f;

        private static readonly int[] LeftSlots = { 1, 3, 6, 25, 26, 7, 8 };
        private static readonly int[] RightSlots = { 2, 5, 4, 13, 14, 9, 10 };
        private static readonly int[] RelicSlots = { 15, 16, 17, 18 };
        private static readonly int[] HandSlots = { 12, 11 };
        private static readonly int[] VisualSlots = { 1, 3, 4, 5, 11, 12, 13, 14 };

        internal static readonly WardrobeState S = new WardrobeState();
        private static string _loadedKey;
        private static RectTransform _tabs;
        private static InputField _nameInput;
        private static readonly List<Outline> Blinks = new List<Outline>();
        private static bool _openWhenReady;
        private static bool _seeding;
        private static bool _masteryBound;
        private static Dictionary<int, int> _mastery;
        private static int _edits;

        private static GameObject _canvasGo;

        internal static bool IsOpen => _canvasGo != null;

        private static GameObject _panelGo;
        private static GameObject _tipGo;
        private static float _paintAt;
        private static RectTransform _side;
        private static RectTransform _stage;
        private static RectTransform _dollBox;
        private static RawImage _doll;
        private static Texture2D _texture;
        private static Text _dollNote;
        private static readonly Dictionary<int, RectTransform> Cells = new Dictionary<int, RectTransform>();
        private static readonly Dictionary<int, Image> Plain = new Dictionary<int, Image>();
        private static string _dollSign;
        private static int _dollJob;
        private static float _dollDue;

        private static Text _race, _gender, _level, _class, _sub, _rank, _skills;
        private static readonly InputField[] BaseInput = new InputField[7];
        private static readonly Text[] TotalText = new Text[7];
        private static Text _free, _rating, _life, _mana, _energy, _warn, _stamp, _updateNote, _artPrice, _buyPrice;
        private static GameObject _artRow;
        private static GameObject _buyRow;
        private const float ArtRowH = 44f;
        private static Button _update;
        private static Text _elixirLabel;
        private static string _statusSeen;
        private static readonly Text[] ArmorText = new Text[5];
        private static readonly Text[] MagicText = new Text[3];

        private static GameObject _askGo;
        private static GameObject _menuGo;
        private static Button _add;
        private const float StripW = PanelW - 32f - 128f;

        internal static Transform Panel => _panelGo != null ? _panelGo.transform : null;

        internal static void Open()
        {
            try
            {
                if (!WardrobeData.Ready())
                {
                    if (!WardrobeData.HasRules())
                    {
                        Notice.Show(Lang.F("Переодевалка: {0}", WardrobeData.Error ?? Lang.T("нет правил игры")), 6f);
                        return;
                    }
                    _openWhenReady = true;
                    WardrobeUpdate.Start();
                    Notice.Show(Lang.T("Переодевалка: загружаю вещи, окно откроется само"), 6f);
                    return;
                }
                var active = WardrobeStore.Active;
                if (active == null)
                {
                    foreach (var m in WardrobeStore.All) { active = m; break; }
                    if (active == null)
                    {
                        Seed();
                        active = WardrobeStore.Add(WardrobeStore.FreeTitle(), S.Pack());
                        _loadedKey = active.Key;
                    }
                    WardrobeStore.ActiveKey = active.Key;
                    WardrobeStore.Touch();
                }
                if (_loadedKey != active.Key) Load(active);
                Build();
                Changed(true);
                WardrobeUpdate.Auto(S.Unknown.Count > 0);
                Journal.Trace("[wardrobe] opened: " + Describe());
            }
            catch (Exception e) { Journal.Fault("[wardrobe] window: " + e); Close(); }
        }

        internal static void Close()
        {
            WardrobePicker.Close();
            WardrobeArt.Close();
            WardrobeCompare.Close();
            WardrobeElixirs.Cancel();
            WardrobeSkills.Cancel();
            _elixirLabel = null;
            _menuGo = null;
            _add = null;
            WardrobeDoll.Forget();
            WardrobeStore.Flush();
            _tabs = null;
            _nameInput = null;
            Blinks.Clear();
            if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            if (_texture != null) UnityEngine.Object.Destroy(_texture);
            _texture = null;
            _canvasGo = null;
            _panelGo = null;
            Untip();
            _paintAt = 0f;
            _side = null;
            _stage = null;
            _dollBox = null;
            _doll = null;
            _dollNote = null;
            _askGo = null;
            _stamp = null;
            _updateNote = null;
            _update = null;
            _statusSeen = null;
            _dollSign = null;
            _dollJob = 0;
            _dollDue = 0f;
            Cells.Clear();
            Plain.Clear();
        }

        internal static void Reread()
        {
            WardrobeStore.Reread();
            _loadedKey = null;
            if (_canvasGo == null) return;
            Close();
            Open();
        }

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            if (_askGo != null) { CloseAsk(); return true; }
            if (WardrobeElixirs.EscapeClose()) return true;
            if (WardrobeSkills.EscapeClose()) return true;
            if (CloseMenu()) return true;
            if (!WardrobePicker.IsOpen && WardrobeArt.EscapeClose()) return true;
            if (WardrobeCompare.EscapeClose()) return true;
            if (WardrobePicker.EscapeClose()) return true;
            Close();
            return true;
        }

        internal static void Tick()
        {
            if (_canvasGo == null) return;
            if (_paintAt > 0f && Time.unscaledTime >= _paintAt) Paint();
            var picture = WardrobeDoll.Take();
            if (picture != null && picture.Job == _dollJob) Show(picture);
            if (_dollDue > 0f && Time.unscaledTime >= _dollDue) { _dollDue = 0f; Order(); }
            Status();
            WardrobePicker.Tick();
            WardrobeStore.Tick();
            float glow = Mathf.PingPong(Time.unscaledTime * 1.6f, 1f);
            foreach (var blink in Blinks)
                if (blink != null) blink.effectColor = new Color(1f, 0.85f, 0.25f, 0.25f + 0.75f * glow);
        }

        private static readonly char[] Currencies = { 't', 'g', 'c', 'u', 'x' };
        private static readonly string[] CurrencyNames = { "таллы", "золото", "реликты", "ратник", "трофеи" };
    }
}
