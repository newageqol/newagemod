using System;
using System.Collections.Generic;
using System.Text;
using Transport.Messages.Common.List;
using Transport.Messages.Responses.Combat;
using Transport.Messages.Responses.Combat.States;
using Transport.Messages.Responses.User.Info;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class FighterHint
    {
        private const float Look = 0.08f;
        private const float Wait = 0.3f;
        private const float Fresh = 3f;
        private const float RankDelay = 0.5f;
        private const float BoardW = 300f;
        private const float NameMax = 146f;
        private const float SrcMax = 92f;
        private const float Gap = 7f;
        private const int CellFont = 9;
        private static int _rowIndex;
        private static float _tableW;
        private static Text _measure;
        private static LayoutElement _ble;

        private static float _lookAt, _hoverAt;
        private static int _hoverId, _shownId;
        private static object _on;
        private static Canvas _canvas;
        private static RectTransform _host;
        private static RectTransform _board;
        private static CanvasGroup _veil;
        private static Text _title, _range, _meta, _branch;
        private static Text _hp, _mp, _sp;
        private static GameObject _drinksGo;
        private static readonly GameObject[] DrinkChip = new GameObject[Drinks.Kinds];
        private static readonly Image[] DrinkIcon = new Image[Drinks.Kinds];
        private static readonly Text[] DrinkLeft = new Text[Drinks.Kinds];
        private static GameObject _barsGo;
        private static Transform _rows;
        private static string _rowsSig = "";
        private static bool _reveal;
        private static int _watchId = -1, _watchLife, _watchMana, _watchStamina, _watchPower, _watchQueue;
        private static bool _watchFriend;
        internal static readonly Dictionary<int, List<UserEnchantmentsResponseItem>> States = new Dictionary<int, List<UserEnchantmentsResponseItem>>();
        internal static readonly Dictionary<int, List<UserEnchantmentsResponseItem>> Rough = new Dictionary<int, List<UserEnchantmentsResponseItem>>();
        internal static readonly Dictionary<int, float> AskedAt = new Dictionary<int, float>();
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();
        private static readonly HashSet<int> AskedNames = new HashSet<int>();
        private static readonly Dictionary<int, float> FirstAsk = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> NudgedAt = new Dictionary<int, float>();
        private static readonly HashSet<int> Swept = new HashSet<int>();
        private static readonly Dictionary<int, float> RankAsk = new Dictionary<int, float>();
        internal static int NamesVersion;
        private static bool _wasFight;
        private static float _sweepAt;
        private static readonly StringBuilder Sig = new StringBuilder();
        private static readonly StringBuilder Meta = new StringBuilder();


        internal static void Tick()
        {
            try
            {
                Listen();
                bool fight = SideButtons.InCombat();
                if (fight != _wasFight) { _wasFight = fight; Forget(); Branches.NewFight(); }
                if (!fight) { Hide(); return; }
                AskRanks();
                Sweep(Cd());
                if (SkillList.Armed) { Hide(); return; }
                if (Time.unscaledTime < _lookAt) return;
                _lookAt = Time.unscaledTime + Look;

                var cd = Cd();
                int id = cd == null ? 0 : Under(cd, false, Slack);
                if (id == 0 || Unity3DHelper.IsOverInterface()) { Hide(); return; }
                var who = cd.GetCharacter(id);
                if (who == null) { Hide(); return; }
                if (id != _hoverId)
                {
                    Hide();
                    _hoverId = id;
                    _hoverAt = Time.unscaledTime + Wait;
                    Ask(id);
                    return;
                }
                if (Time.unscaledTime < _hoverAt) return;
                var ch = cd.GetCharacter(id);
                if (ch == null) { Hide(); return; }

                Build();
                bool fresh = _shownId != id || !_board.gameObject.activeSelf;
                Fill(ch, cd);
                _shownId = id;
                if (fresh)
                {
                    _veil.alpha = 0f;
                    _reveal = true;
                    _board.gameObject.SetActive(true);
                    return;
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(_board);
                if (_reveal) { _reveal = false; Place(); _veil.alpha = 1f; }
                else Fit();
                float at;
                if (!AskedAt.TryGetValue(id, out at) || Time.unscaledTime - at > Fresh) Ask(id);
            }
            catch (Exception e) { Plugin.Caught("[fighter] hint: " + e.Message); }
        }

        private static void Hide()
        {
            _hoverId = 0;
            _shownId = 0;
            if (_board != null && _board.gameObject.activeSelf) _board.gameObject.SetActive(false);
        }

        internal static ICombatData Cd()
        {
            try { return Controllers.User?.CombatData; }
            catch { return null; }
        }

        internal static int Under(ICombatData cd)
        {
            return Under(cd, true);
        }

        internal static int Under(ICombatData cd, bool playersOnly)
        {
            return Under(cd, playersOnly, Slack);
        }

        private const int Memo = 4;
        private static readonly int[] MemoId = new int[Memo];
        private static readonly float[] MemoSlack = new float[Memo];
        private static readonly bool[] MemoOnly = new bool[Memo];
        private static int _memoFrame = -1;
        private static int _memoCount;

        internal static int Under(ICombatData cd, bool playersOnly, float slack)
        {
            int frame = Time.frameCount;
            if (_memoFrame != frame) { _memoFrame = frame; _memoCount = 0; }
            for (int i = 0; i < _memoCount; i++)
                if (MemoOnly[i] == playersOnly && MemoSlack[i] == slack) return MemoId[i];

            int found = Pick(cd, playersOnly);
            if (_memoCount < Memo)
            {
                MemoOnly[_memoCount] = playersOnly;
                MemoSlack[_memoCount] = slack;
                MemoId[_memoCount] = found;
                _memoCount++;
            }
            return found;
        }

        private static int Pick(ICombatData cd, bool playersOnly)
        {
            AbstractCharacter pick;
            if (!FlashLook.Under(out pick))
            {
                var camera = Eye();
                if (camera == null) return 0;
                pick = Ray(cd, camera, false) ?? OnHex(cd, false);
            }
            if (pick == null) return 0;
            return playersOnly && pick.IsBot ? 0 : pick.UserId;
        }

        internal static AbstractCharacter OnHex(ICombatData cd, bool aliveOnly)
        {
            AbstractCharacter corpse = null;
            try
            {
                OffsetCoord hex;
                if (!SkillList.HexUnder(out hex) || hex == null) return null;
                foreach (var pair in cd.Characters)
                {
                    var ch = pair.Value;
                    if (ch == null || ch.UserId == 0) continue;
                    var spot = ch.HexGridPosition;
                    if (spot == null || !spot.Equals(hex)) continue;
                    if (!ch.Dead && ch.Initialized) return ch;
                    if (!aliveOnly && corpse == null) corpse = ch;
                }
            }
            catch (Exception e) { Plugin.Caught("[fighter] cell under mouse: " + e.Message); }
            return corpse;
        }

        private static readonly RaycastHit[] Beam = new RaycastHit[64];

        internal static AbstractCharacter Ray(ICombatData cd, Camera camera, bool aliveOnly)
        {
            var ray = camera.ScreenPointToRay(Input.mousePosition);
            int found = Physics.RaycastNonAlloc(ray, Beam, 1000f);
            AbstractCharacter best = null, corpse = null;
            float near = float.MaxValue, low = float.MaxValue;
            for (int i = 0; i < found; i++)
            {
                var hit = Beam[i];
                if (hit.collider == null) continue;
                var who = cd.FindCharacterByGameObject(hit.collider.gameObject);
                if (who == null || who.UserId == 0) continue;
                if (who.Dead || !who.Initialized)
                {
                    if (aliveOnly || hit.distance >= low) continue;
                    low = hit.distance;
                    corpse = who;
                    continue;
                }
                if (hit.distance >= near) continue;
                near = hit.distance;
                best = who;
            }
            return best ?? corpse;
        }

        internal const float Slack = 0.012f;

        internal static Camera Eye()
        {
            var view = CombatView();
            return view != null ? view.CombatCamera : null;
        }

        internal static CombatLocationView CombatView()
        {
            var view = BaseLocationView.GetInstance() as CombatLocationView;
            return view != null ? view : null;
        }

        private static readonly TextGenerator Gauge = new TextGenerator();

        private static Sprite _heart;
    }
}
