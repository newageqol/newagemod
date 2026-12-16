using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.Chat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class ChatDock
    {
        private const float Edge = 0f;
        private const float Gap = 8f;
        private const float Pad = 6f;
        private const float BarsWidth = 180f;
        private const float ListWidth = 208f;
        private const float InputHeight = 22f;
        private const float TabHigh = 12f;
        private static RectTransform _tabsRt;
        private static RectTransform _viewRt;
        private static float _tabsPad;
        private static bool _tabsDown;
        private const float RowGap = 4f;
        private const float Sink = 16f;

        private static readonly Color[] Paints =
        {
            new Color(0.72f, 0.16f, 0.13f, 1f),
            new Color(0.18f, 0.36f, 0.74f, 1f),
            new Color(0.78f, 0.62f, 0.14f, 1f),
            new Color(0.22f, 0.60f, 0.26f, 1f),
            new Color(0.58f, 0.38f, 0.80f, 1f),
        };

        private static readonly Text[] Values = new Text[5];
        private static readonly RectTransform[] Fills = new RectTransform[5];
        private static readonly Image[] Marks = new Image[5];
        private static GameObject _levelRow;
        private static RectTransform _levelBar;
        private static bool _levelTip;
        private static string _levelSaid;
        private const int BarFont = 11;
        private const int BarLeast = 6;
        private static readonly string[] Fitted = new string[5];
        private static readonly float[] FitRoom = new float[5];
        private const float ClockHigh = 13f;
        private const float KeySide = 24f;
        private const float KeyGap = 2f;
        private static Text _clock;
        private static Text _count;
        private static string _shown = "";
        private static string _clockPlace = "";
        private static bool _clockOk;

        private static readonly Button[] Sheets = new Button[2];
        private static readonly Text[] SheetLabels = new Text[2];

        internal static readonly ChatContentHolder Talk = new ChatContentHolder();
        internal static readonly ChatContentHolder Battle = new ChatContentHolder();
        private static readonly List<ChatResponseMessage> Line = new List<ChatResponseMessage>();
        private static readonly List<ChatResponseMessage> Tail = new List<ChatResponseMessage>();
        private static readonly List<ChatResponseMessage> Fresh = new List<ChatResponseMessage>();
        internal const int Keep = 999;
        private const int Page = 150;
        private const int Letters = 5000;
        private static readonly StringBuilder Pen = new StringBuilder();
        private static bool _redo;
        private static int _mapId = -1;
        private static int _mapType = -1;
        private static readonly List<ChatResponseMessage> World = new List<ChatResponseMessage>();
        private static bool _stashed;
        private static int _worldMap = -1;
        private static float _twinsUntil;
        private static readonly HashSet<string> Wiped = new HashSet<string>();
        private static float _flushAt;

        private static GameObject _canvasGo;
        private static Canvas _canvas;
        private static RectTransform _root;
        private static RectTransform _sheet;
        private static RectTransform _hat;
        private static RectTransform _hatRim;
        private static RectTransform _wingL;
        private static RectTransform _wingLRim;
        private static RectTransform _wingR;
        private static RectTransform _wingRRim;
        private const float TabCurve = 14f;
        private static ChatPanelContent _view;
        private static Transform _rowsHost;
        private static GameObject _rowPrefab;
        private static readonly ListWrapper<UserRowInfoMessage>[] Lists = new ListWrapper<UserRowInfoMessage>[4];
        private static readonly Action[] ListHooks = { () => ListChanged(0), () => ListChanged(1), () => ListChanged(2), () => ListChanged(3) };
        private static readonly string[] ListCaptions = { Lang.T("в локации: "), Lang.T("в клане: "), Lang.T("в альянсе: "), Lang.T("друзей: ") };
        private static readonly Button[] ListSheets = new Button[4];
        private static readonly Text[] ListLabels = new Text[4];
        private static int _list;
        private static float _listAt;
        private static int _listDue;
        private static object _listHeard;
        private static RectTransform _listTabsRt;
        internal static RectTransform ListStrip => _listTabsRt;
        private static RectTransform _boxRt;
        private static UserContextMenuResolver _resolver;
        private static InputField _input;
        private static GameObject _chip;
        private static Text _chipText;
        private static Image _chipBack;
        private static Image _chipMark;
        private static bool _chipPicked;
        private static bool _chipHover;
        private static int _tab;
        private static int _to;
        private static string _toName = "";

        private static readonly Regex Paints2 = new Regex("</?color[^>]*>", RegexOptions.Compiled);
        private static readonly Regex Names = new Regex(@"<link=(\d+)><u>( » )?([^<]*?)</u></link>", RegexOptions.Compiled);
        private static readonly Regex FirstName = new Regex("</u></link>", RegexOptions.Compiled);

        private static float _next;
        private static float _readyAt;
        private static float _bottomAt;
        private static float _tailUntil;
        private static string _scene = "";

        private sealed class Raise
        {
            internal RectTransform Rt;
            internal Vector2 Home;
            internal Vector3 Size;
            internal bool Up;
            internal float Look;
        }

        private static readonly string[] Paths = { "Canvas/CombatCommandPanel", "Canvas/BottomPanel" };
        private static readonly Dictionary<string, Raise> Raises = new Dictionary<string, Raise>();

        internal static bool Active => _root != null;

        internal static bool Typing => _input != null && _input.isFocused;

        internal static RectTransform Area => _canvasGo != null ? (RectTransform)_canvasGo.transform : null;

        private const float Want = 172f;

        internal static float PanelHeight => Fits(Want + CombatBar.Spare) + Edge;

        internal static float LeftPixels
        {
            get
            {
                if (_root == null || _canvasGo == null) return 0f;
                return (Screen.width - _root.sizeDelta.x * Scale(Sheet())) * 0.5f;
            }
        }

        private const float Wide = 960f;

        internal static float Span => _root != null ? _root.sizeDelta.x : Wide;

        internal static RectTransform Root => _root;

        internal static float RightEdge => _root != null
            ? _root.anchoredPosition.x + _root.sizeDelta.x * (1f - _root.pivot.x)
            : Span * 0.5f;

        internal static float PanelPixels
        {
            get
            {
                if (!Active || _canvasGo == null) return 0f;
                return PanelHeight * Scale(Sheet());
            }
        }

        internal static float SinkPixels => Active && _canvasGo != null ? (Sink - Edge) * Scale(Sheet()) : 0f;

        internal static void Wake()
        {
            _next = 0f;
            foreach (var raise in Raises.Values) raise.Look = 0f;
        }

        internal static void Tick()
        {
            try
            {
                Keys();
                bool deep = Time.unscaledTime >= _next;
                if (deep) _next = Time.unscaledTime + 0.1f;

                string scene = deep ? SceneManager.GetActiveScene().name : _scene;
                if (scene != _scene)
                {
                    _scene = scene;
                    Lift(0f, true);
                    Raises.Clear();
                    Homes.Clear();
                    _readyAt = Time.unscaledTime + 0.15f;
                    if (SideButtons.InCombat()) Restart();
                    if (_stashed || _mapType == 2)
                    {
                        Fresh.Clear();
                        _redo = true;
                        _flushAt = 0f;
                    }
                    else Moved(-1, -1);
                    if (_root != null) Rebind();
                }
                if ((_redo || Fresh.Count > 0) && Time.unscaledTime >= _flushAt) Render();

                if (!SideButtons.InWorld())
                {
                    if (!SideButtons.LoggedIn()) { _awayAt = 0f; Drop(); return; }
                    if (_awayAt <= 0f) _awayAt = Time.unscaledTime;
                    if (deep && Time.unscaledTime - _awayAt > 0.6f) Drop();
                    return;
                }
                _awayAt = 0f;
                if (_root == null)
                {
                    if (!deep || Time.unscaledTime < _readyAt) return;
                    _readyAt = Time.unscaledTime + 0.1f;
                    Build();
                    if (_root == null) return;
                }
                Place(deep);
                if (_listDue > 0 && Time.frameCount > _listDue) { _listDue = 0; Refill(); }
                if (deep) { Watch(); Freshen(); Aim(SideButtons.InCombat(), false); ListAim(false); Paint(); }
                ChatFeed.Watch(_view);
                Bottom();
            }
            catch (Exception e) { Plugin.Fault("[dock] " + e.Message); Drop(); }
        }

        private static readonly List<Posted> Sent = new List<Posted>();
        private static readonly HashSet<ChatResponseMessage> Lost = new HashSet<ChatResponseMessage>();

        private static readonly ChatContentHolder Found = new ChatContentHolder();
        private static readonly List<ChatResponseMessage> Sys = new List<ChatResponseMessage>();
        private static GameObject _seekGo;
        private static InputField _seekField;
        private static Button _seekButton;
        private static Text _seekLabel;
        private static string _seek = "";

        private static readonly List<Logged> Trail = new List<Logged>();

        private static bool _snapDown;

        private static bool _sceneDue;
        private static int _carryMark;

        private static bool _urgent;
        private static bool _unread;

        private static readonly Dictionary<Type, System.Reflection.FieldInfo> TextFields =
            new Dictionary<Type, System.Reflection.FieldInfo>();

        private static void WipeOpen()
        {
            try
            {
                if (_tab == 1) WipeBoard();
                else WipeTalk();
                if (_view != null) _view.SetChatContent(_tab == 1 ? Board() : Talk);
                Plugin.Trace("[dock] cleared tab " + (_tab == 1 ? "'System'" : "'Chat'") + ", the other one untouched");
            }
            catch (Exception e) { Plugin.Caught("[dock] tab clear: " + e.Message); }
        }

        private static void WipeTalk()
        {
            Talk.Clear();
            if (Wiped.Count > 3000) Wiped.Clear();
            Forget(Line);
            Forget(Tail);
            Forget(World);
            Line.Clear();
            Tail.Clear();
            Fresh.Clear();
            Lost.Clear();
            World.Clear();
            _redo = false;
            _tailUntil = 0f;
        }

        private static void WipeBoard()
        {
            Battle.Clear();
            Sys.Clear();
            Found.Clear();
            Trail.Clear();
        }

        private static int _snap;
        private static float _emptyAt;
        private static bool _wasEmpty;

        private static bool _eat;
        private static float _probeAt = -1f;

        private static string _said = "";

        private static bool _fallen;

        private const int ShroomFace = 16852;

        private static RectTransform _back;
        private static float _backAt;
        private static int _backCount;

        private static RectTransform _row;
        private static float _rowAt;

        private const float TightGap = 8f;
        private static HorizontalOrVerticalLayoutGroup _rowGroup;
        private static float _rowSpacing;
        private static TextAnchor _rowAlign;
        private static bool _rowKept;
        private static bool _rowTold;

        private static bool _centerOn;
        private static float _centerScale = 1f;
        private static int _rowSig;

        private const float Small = 0.7f;

        private static readonly Dictionary<RectTransform, Vector2> Homes = new Dictionary<RectTransform, Vector2>();

        private static readonly Vector3[] Corners = new Vector3[4];

        private static float _awayAt;

        private static TMP_Text _ink;

        private const string MapScene = "GlobalMapLocation";
        private static bool _listDown;

        private const float RowScale = 0.72f;

        private static Vector2 _menuAt;
        private static float _menuAtTime = -100f;

        private const float RowHigh = 22f;

        private static readonly List<UserRowInfoMessage> Watched = new List<UserRowInfoMessage>();
        private static readonly Dictionary<int, AbstractCharacter> Seen = new Dictionary<int, AbstractCharacter>();
        private static object _seenFight;
        private static int _castMark;

        private const float OnlineEvery = 60f;
        private static float _onlineAt = -OnlineEvery;

        private static int _rowLastId;
        private static float _rowLastAt;

        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private static bool _asMenu;

        private static Sprite _capUp;
        private static Sprite _capDown;

        private static GameObject _tipGo;
        private static Text _tipText;

        private static readonly Color ChipIdle = new Color(1f, 1f, 1f, 0f);
        private static readonly Color ChipPicked = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, 0.3f);

        private static bool _want;
        private static bool _all;
    }
}
