using System;
using System.Text;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.User.Friends;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class OnlineWindow
    {
        private const float BarH = 42f;
        private const float PanelW = 420f;
        private const float PanelH = 580f;
        private const float MinH = 260f;
        private const float MinW = 404f;
        private const float TopH = 56f;
        private const float GripH = 14f;

        private static GameObject _canvasGo;
        private static GameObject _panelGo;
        private static Transform _rows;
        private static ScrollRect _scroll;
        private static GameObject _rowPrefab;
        private static UserContextMenuResolver _resolver;
        private static Text _title;
        private static Text _status;
        private static CanvasGroup _rowsFade;
        private static float _autoAt;
        private static bool _keepScroll;
        private static InputField _filter;
        private static Text _modeText;
        private static Button _mode;
        private static Text _friendsText;
        private static bool _friends;
        private static int _seenFriends = -1;
        private static bool _byClan;
        private static string _query = "";
        private static int _seenVersion = -1;
        private static int _seenCharms = -1;
        private static float _pollAt;
        private static string _drawn;
        private static readonly StringBuilder DrawnText = new StringBuilder();

        private sealed class Dressed
        {
            internal UserRowWidget Widget;
            internal OnlinePlayer Player;
            internal string Shape;
        }

        private static readonly List<Dressed> Dressing = new List<Dressed>();
        private static float _iconAt;
        private static bool _wantOpen;
        private static float _reopenAt;
        private static Sprite _round16;
        private static Sprite _round8;
        private static readonly List<KeyValuePair<UserRowWidget, OnlinePlayer>> Pending = new List<KeyValuePair<UserRowWidget, OnlinePlayer>>();
        private static readonly Dictionary<string, string> RightsNames = new Dictionary<string, string>();
        private static readonly Dictionary<string, int> ClassByName = BuildClasses();

        internal static void Toggle()
        {
            if (_canvasGo != null) { Close(); return; }
            Open();
        }

        internal static int Under;

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            Close();
            return true;
        }

        internal static void Open()
        {
            try
            {
                Under = ModalDialogList.GetCount();
                _query = "";
                Build();
                _wantOpen = true;
                _seenVersion = -1;
                if (!OnlineList.Busy) OnlineList.Refresh();
                Rebuild();
            }
            catch (Exception e) { Plugin.Fault("[online] window: " + e); Close(); }
        }

        private static void Reopen()
        {
            try
            {
                Build();
                _seenVersion = -1;
                Rebuild();
                Plugin.Trace("[online] window recreated after scene change");
            }
            catch (Exception e) { Plugin.Caught("[online] recreate: " + e.Message); Teardown(); }
        }

        internal static void Close()
        {
            _wantOpen = false;
            Teardown();
        }

        private static void Teardown()
        {
            try
            {
                if (_panelGo != null) UnityEngine.Object.Destroy(_panelGo);
                if (_canvasGo != null) CanvasFactory.ReleaseCanvas(ECanvasType.UserMenuWindow, _canvasGo);
            }
            catch (Exception e)
            {
                Plugin.Caught("[online] close: " + e.Message);
                if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            }
            _canvasGo = null;
            _panelGo = null;
            _rows = null;
            _rowsFade = null;
            _scroll = null;
            _title = null;
            _status = null;
            _drawn = null;
            _filter = null;
            _modeText = null;
            _mode = null;
            _friendsText = null;
            Friends.Unwatch();
            Friends.Drop();
            Pending.Clear();
            OnlineCharms.Forget();
        }

        internal static string KeyHint()
        {
            string spec = Hotkeys.Text(Hotkeys.Of("win:online"));
            return string.IsNullOrEmpty(spec) || spec == "—" ? "" : " (" + spec + ")";
        }

        internal static void Tick()
        {
            if (_wantOpen && _panelGo == null)
            {
                if (Time.unscaledTime < _reopenAt) return;
                _reopenAt = Time.unscaledTime + 0.5f;
                Teardown();
                if (SideButtons.InWorld()) Reopen();
                return;
            }
            if (_canvasGo == null) return;
            Friends.Tick();
            OnlineCharms.Tick();
            if (Time.unscaledTime >= _iconAt)
            {
                _iconAt = Time.unscaledTime + 1f;
                RetryIcons();
                OnlineCharms.Retry();
            }
            if (Time.unscaledTime < _pollAt) return;
            _pollAt = Time.unscaledTime + 0.2f;
            Auto();
            int v = OnlineList.Version;
            if (v != _seenVersion || (_friends && Friends.Version != _seenFriends))
            {
                _seenVersion = v;
                _seenFriends = Friends.Version;
                _seenCharms = OnlineCharms.Version;
                _keepScroll = true;
                Rebuild();
                _keepScroll = false;
                return;
            }
            if (OnlineCharms.Version != _seenCharms)
            {
                _seenCharms = OnlineCharms.Version;
                Dress();
            }
            Pace();
        }

        private static void Auto()
        {
            if (Time.unscaledTime < _autoAt || OnlineList.Busy || OnlineList.Wait > 0) return;
            _autoAt = Time.unscaledTime + 3f;
            if (_friends) Friends.Ask();
            OnlineList.Refresh();
        }

        private static void Pace()
        {
            if (_status == null) return;
            Say(StatusText(Shown.Count));
        }

        private static string _statusShape;
        private static Vector2 _statusBox;

        private static void Say(string text)
        {
            if (_status == null) return;
            if (_status.text != text) _status.text = text;
            string shape = Shape(text);
            var box = _status.rectTransform.rect.size;
            if (shape == _statusShape && box == _statusBox) return;
            _statusShape = shape;
            _statusBox = box;
            int size = Fit(_status, shape, box, 13, 9);
            if (_status.fontSize != size) _status.fontSize = size;
        }

        private static readonly StringBuilder ShapeText = new StringBuilder();

        private static string Shape(string text)
        {
            ShapeText.Length = 0;
            int run = 0;
            foreach (char c in text)
            {
                if (char.IsDigit(c)) { run++; continue; }
                if (run > 0) { ShapeText.Append('8', Math.Max(run, 2)); run = 0; }
                ShapeText.Append(c);
            }
            if (run > 0) ShapeText.Append('8', Math.Max(run, 2));
            return ShapeText.ToString();
        }

        private static int Fit(Text label, string sample, Vector2 box, int max, int min)
        {
            if (box.x <= 0f || box.y <= 0f || label.font == null) return max;
            var maker = label.cachedTextGeneratorForLayout;
            float unit = label.pixelsPerUnit > 0f ? label.pixelsPerUnit : 1f;
            for (int size = max; size > min; size--)
            {
                var settings = label.GetGenerationSettings(box);
                settings.resizeTextForBestFit = false;
                settings.fontSize = size;
                if (maker.GetPreferredHeight(sample, settings) / unit <= box.y) return size;
            }
            return min;
        }

        private static void Dress()
        {
            foreach (var row in Dressing)
            {
                if (row.Widget == null) continue;
                string shape = OnlineCharms.Shape(row.Player);
                if (shape == row.Shape) continue;
                row.Shape = shape;
                OnlineCharms.Redress(row.Widget, row.Player);
            }
            Say(StatusText(Shown.Count));
        }

        private static string StatusText(int shown)
        {
            string st = OnlineList.Status ?? "";
            int age = OnlineList.Age;
            if (age >= 0 && !OnlineList.Busy && !st.StartsWith(Lang.T("Ошибка"), StringComparison.Ordinal))
            {
                int wait = OnlineList.Wait;
                st = (st.Length > 0 ? st + " · " : "") + (wait > 0 ? Lang.F("обновление через {0} с", wait) : Lang.T("обновляю…"));
            }
            if (OnlineCharms.Gathering && st.Length > 0) st += Lang.T(" · заклятия загружаются…");
            if (_friends && !Friends.Loaded) st = Lang.T("список друзей загружается…") + (st.Length > 0 ? " · " + st : "");
            else if (_friends && Friends.List.Count == 0) st = Lang.T("друзей пока нет") + (st.Length > 0 ? " · " + st : "");
            if (_query.Length > 0) st = Lang.F("найдено {0}", shown) + (st.Length > 0 ? " · " + st : "");
            return st;
        }

        internal static GameObject RowPrefab()
        {
            if (_rowPrefab != null) return _rowPrefab;
            var holder = VisualPrefabsHolder.Instance.ChatUserListPanelContentPrefab?.GetComponent<ChatUserListPanelContent>();
            _rowPrefab = holder != null ? AccessTools.Field(typeof(ChatUserListPanelContent), "SmallUserRowPrefab")?.GetValue(holder) as GameObject : null;
            return _rowPrefab;
        }

        private static readonly List<OnlinePlayer> Everyone = new List<OnlinePlayer>();
        private static readonly List<OnlinePlayer> Shown = new List<OnlinePlayer>();

        private static readonly Dictionary<string, KeyValuePair<bool, float>> Atlas = new Dictionary<string, KeyValuePair<bool, float>>();

        private static Sprite _disc, _ring;

        private static readonly System.Collections.Generic.Dictionary<int, Sprite> Rounds =
            new System.Collections.Generic.Dictionary<int, Sprite>();
    }
}
