using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed partial class SkillList
    {
        private const float Side = 46f;
        internal const float Gap = 4f;
        private const int Columns = 6;
        private const float TopGap = 104f;
        private const float SideGap = 14f;

        internal enum Kind { Abilities, Tricks, Things, Spells, Potions }

        internal static readonly SkillList Abilities = new SkillList(Kind.Abilities);
        internal static readonly SkillList Tricks = new SkillList(Kind.Tricks);
        internal static readonly SkillList Things = new SkillList(Kind.Things);
        internal static readonly SkillList Spells = new SkillList(Kind.Spells);
        internal static readonly SkillList Potions = new SkillList(Kind.Potions);

        private static readonly SkillList[] Lists = { Abilities, Tricks, Things, Spells, Potions };
        private static readonly SkillList[] Every = { Abilities, Tricks, Things, Spells, Potions };

        private static readonly int[][] Shelves =
        {
            new[] { 70048, 70046, 70040, 16102, 16105, 16123, 16101, 16104, 16122, 16100, 16103, 16121, 16124 },
            new[] { 70043, 70045, 70041, 16202, 16205, 16208, 16201, 16204, 16207, 16200, 16203, 16206, 16209 },
            new[] { 70044, 70047, 16505, 16081, 16302, 16080, 16099, 16301, 16098, 16079, 16300, 16303, 16088 },
            new[] { 16857, 16852, 16853, 16858, 16854, 16856 },
        };

        private static readonly Color[] ShelfPaints =
        {
            new Color(0.86f, 0.22f, 0.18f, 1f),
            new Color(0.30f, 0.52f, 0.92f, 1f),
            new Color(0.92f, 0.74f, 0.20f, 1f),
            new Color(0.32f, 0.74f, 0.34f, 1f),
        };

        private static int Shelf(int id)
        {
            for (int i = 0; i < Shelves.Length; i++)
                if (Array.IndexOf(Shelves[i], id) >= 0) return i;
            return -1;
        }

        private static int ByShelf(IQuickButton a, IQuickButton b)
        {
            int sa = Shelf(a.Id), sb = Shelf(b.Id);
            if (sa != sb) return sa.CompareTo(sb);
            int byPlace = Array.IndexOf(Shelves[sa], a.Id).CompareTo(Array.IndexOf(Shelves[sb], b.Id));
            return byPlace != 0 ? byPlace : a.Id.CompareTo(b.Id);
        }

        private static Sprite ShelfMark(int shelf)
        {
            switch (shelf)
            {
                case 1: return Icons.Drop();
                case 2: return Icons.Bolt();
                case 3: return Icons.Mushroom();
                default: return Icons.Heart();
            }
        }

        private static float _ateAt;

        internal static void Ate()
        {
            _ateAt = Time.unscaledTime;
        }

        internal static bool Eaten()
        {
            if (_ateAt <= 0f) return false;
            bool fresh = Time.unscaledTime - _ateAt <= 1f;
            _ateAt = 0f;
            return fresh;
        }

        internal static void Aims(HashSet<int> into)
        {
            foreach (var one in Every)
            {
                if (one._cellPick != 0) into.Add(one._cellPick);
                if (one._hexPick != 0) into.Add(one._hexPick);
            }
        }

        private const int Cap = 17;

        private readonly bool _tricks;
        private readonly bool _things;
        private readonly bool _spells;
        private readonly bool _potions;
        private readonly string _tag;

        private SkillList(Kind kind)
        {
            _tricks = kind == Kind.Tricks;
            _potions = kind == Kind.Potions;
            _things = kind == Kind.Things || _potions;
            _spells = kind == Kind.Spells;
            _tag = _tricks ? "[dodges]" : _potions ? "[potions]" : _things ? "[things]" : _spells ? "[magic]" : "[skills]";
        }

        private bool Native => _tricks || _things || _spells;

        internal static bool Armed => Abilities._armed != null || Tricks._armed != null || Things._armed != null || Spells._armed != null || Potions._armed != null;

        internal static List<IQuickButton> Of(Kind kind)
        {
            var one = kind == Kind.Tricks ? Tricks : kind == Kind.Things ? Things : kind == Kind.Spells ? Spells : kind == Kind.Potions ? Potions : Abilities;
            try { return one.All(); }
            catch { return new List<IQuickButton>(); }
        }

        internal static bool UseSpell(int id)
        {
            var book = Spells;
            if (!GameState.InCombat() || Spectate.Peeking) return false;
            if (book.Native && !CombatBar.On) return false;
            var skill = book.Skill(id);
            if (skill == null) return false;
            book.Tap(skill);
            return true;
        }

        internal static bool Use(int id)
        {
            foreach (var one in new[] { Abilities, Tricks, Spells, Potions, Things })
            {
                var skill = one.Skill(id);
                if (skill == null) continue;
                one.Tap(skill);
                return true;
            }
            Journal.Trace("[skills] no button found for key " + id);
            return false;
        }

        internal static bool Use(string kind, int id)
        {
            var one = kind == "trick" ? Tricks : kind == "spell" ? Spells : kind == "skill" ? Abilities : null;
            if (one == null) return Use(id);
            var skill = one.Skill(id);
            if (skill == null && id == DodgesButtonStateHolder.HantingOnButtonId) skill = one.Skill(DodgesButtonStateHolder.HantingOffButtonId);
            if (skill == null) { Journal.Trace("[skills] no button for key " + kind + ":" + id); return false; }
            one.Tap(skill);
            return true;
        }

        internal static RectTransform ThingsPanel => Things._panelGo != null && Things._panelGo.activeInHierarchy ? (RectTransform)Things._panelGo.transform : null;

        internal static int TrickCount => Tricks._panelGo != null && Tricks._panelGo.activeInHierarchy ? Tricks.Live.Count : 0;

        internal static void Tick()
        {
            Abilities.Step();
            Tricks.Step();
            Things.Step();
            Spells.Step();
            Potions.Step();
        }

        internal static void Rehide()
        {
            Abilities.Cloak();
            Tricks.Cloak();
            Things.Cloak();
            Spells.Cloak();
        }

        private void Cloak()
        {
            if (_found && _hidden != null && _hidden.activeSelf) Veil(_hidden, true);
        }

        internal static void Aim()
        {
            if (Input.GetMouseButtonDown(0)) _ateAt = 0f;
            Abilities.Target();
            Tricks.Target();
            Things.Target();
            Spells.Target();
            Potions.Target();
        }

        internal static bool EscapeClose()
        {
            bool done = Abilities.Cancel();
            if (Tricks.Cancel()) done = true;
            if (Things.Cancel()) done = true;
            if (Potions.Cancel()) done = true;
            return Spells.Cancel() || done;
        }

        private GameObject _canvasGo;
        private GameObject _panelGo;
        private Transform _cells;
        private float _pollAt;
        private float _sourceAt;
        private GameObject _hidden;
        private bool _found;
        private CombatButtonsController _ctrl;
        private IQuickButton _armed;
        private sealed class Cell
        {
            internal Image Icon;
            internal Image Dim;
            internal Outline Edge;
            internal Button Press;
            internal Image Mark;
            internal Image Lit;
            internal Image Cool;
            internal Text Left;
            internal Text Count;
            internal string Block;
            internal int Chance = -1;
        }

        private readonly Dictionary<int, Cell> Live = new Dictionary<int, Cell>();
        private readonly Dictionary<int, float> Used = new Dictionary<int, float>();
        private readonly Dictionary<int, string> Told = new Dictionary<int, string>();
        private readonly HashSet<int> Asked = new HashSet<int>();
        private GameObject _tipGo;
        private Text _tipText;
        private int _tipFor;
        private bool _listening;
        private static Texture2D _cursor;
        private int _hexPick;
        private int _hexFor;
        private OffsetCoord _hexAt;
        private bool _hexOk = true;
        private AbstractCharacter _lit;
        private MaterialPropertyBlock _paint;
        private Renderer _painted;
        private GameObject _stopGo;
        private GameObject _upGo, _downGo;
        private Image _upPic, _downPic;
        private int _page;
        private int _total;

        private static int _whoFrame = -1;
        private static int _whoId;
        private static ICombatData _whoFight;

        private static readonly Color Fits = new Color(0.2f, 1.3f, 0.25f, 1f);
        private static readonly Color Wrong = new Color(1.3f, 0.15f, 0.1f, 1f);

        private int _cellPick;
        private bool _cellOk;
        private bool _cellSet;
        private OffsetCoord _cell;
        private AbstractCharacter _first;
        private static CameraControl _rig;

        private static HexGridControl _pad;
        private static int _padFrame = -1;
        private static bool _padOk;
        private static OffsetCoord _padHex;
        private static bool _padSaid;
        private static float _padAt;
        private static float _rigAt;
        private static bool _gridAsked;
        private static readonly RaycastHit[] Beam = new RaycastHit[64];

        private const float Narrowest = 22f;

        private static readonly Dictionary<Type, System.Reflection.FieldInfo> _schoolField = new Dictionary<Type, System.Reflection.FieldInfo>();
        private static readonly Dictionary<Type, System.Reflection.PropertyInfo> _schoolProp = new Dictionary<Type, System.Reflection.PropertyInfo>();
        private static readonly HashSet<Type> _schoolSaid = new HashSet<Type>();

        private readonly Dictionary<int, int> Schooled = new Dictionary<int, int>();
        private Comparison<IQuickButton> _order;

        private string _rankText;
        private readonly Dictionary<int, int> Placed = new Dictionary<int, int>();

        private const float EditSide = 26f;
        private bool _arrange;
        private GameObject _editGo;
        private GameObject _editTick;
        private Text _editNote;
        private bool _editHover;

        private const int SpellColumns = 9;
        private const float FoldGap = 6f;
        private GameObject _foldGo;
        private RectTransform _foldMark;
        private bool _foldHover;

        private int _dragId;
        private GameObject _ghost;
        private readonly Dictionary<Transform, int> Spots = new Dictionary<Transform, int>();

        private GameObject _gap;
        private CanvasGroup _liftedFade;
        private int _gapAt = -1;

        private static readonly RoundType[] Rounds = { RoundType.COMBAT_ROUND, RoundType.WALK_ROUND };

        private readonly List<IQuickButton> Bag = new List<IQuickButton>();
        private readonly List<IQuickButton> Sheet = new List<IQuickButton>();
        private readonly HashSet<int> Seen = new HashSet<int>();
        private readonly List<int> Sig = new List<int>();

        private static readonly Dictionary<int, int> Arrival = new Dictionary<int, int>();
        private static int _arrivals;

        private const float DockGap = 8f;
        private const float DockPad = 7f;
        private const float ShelfGap = 5f;
        private const float DockBiggest = 56f;
        private const float DockSmallest = 24f;

        private readonly Dictionary<int, Image> Marks = new Dictionary<int, Image>();
        private readonly int[] ShelfCount = new int[4];
        private float _dockSide;

        private Vector2 _dockSize;

        private static readonly string[] Digits = Numbers();

        private static int _overRound = -1;
        private static ICombatData _overFight;

        private readonly Dictionary<int, string> Firm = new Dictionary<int, string>();
        private readonly Dictionary<string, float> Sent = new Dictionary<string, float>();

        private const float TapGap = 0.45f;
        private int _tapId;
        private float _tapAt = -10f;

        private const string OffPhase = "не в этой фазе";
        private const string Poor = "не хватает зарядов";
        private const string Sending = "применяю…";

        private static IQuickButton _paid;
        private static bool _onPaid;
    }
}

namespace NewAgeQoL
{
}
