using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Transport.Messages.Responses.Combat.Buttons;
using Transport.Messages.Responses.Hints;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed partial class SkillList
    {
        private void Step()
        {
            try
            {
                if (Native && !CombatBar.On) { Off(); return; }
                if (!SideButtons.InCombat() || Spectate.Peeking) { Off(); return; }
                if (_things) Roll();
                if (Time.unscaledTime < _pollAt) return;
                _pollAt = Time.unscaledTime + 0.06f;
                Source();
                if (!_found) { Close(); return; }
                Veil(_hidden, true);
                if (_canvasGo == null) Build();
                Refresh();
                Stop();
                Place();
            }
            catch (Exception e) { Plugin.Caught(_tag + " " + e.Message); }
        }

        private static int Whom(ICombatData cd)
        {
            if (_whoFrame == Time.frameCount && ReferenceEquals(cd, _whoFight)) return _whoId;
            _whoFrame = Time.frameCount;
            _whoFight = cd;
            _whoId = FighterHint.Under(cd, false);
            return _whoId;
        }

        private void Target()
        {
            try
            {
                if (_armed == null || (Native && !CombatBar.On) || !SideButtons.InCombat() || Spectate.Peeking) { if (_armed != null) Disarm(); return; }
                if (Input.GetMouseButtonDown(1)) { Disarm(); return; }
                if (!Soft(Why(_armed))) { Disarm(); return; }

                var cd = FighterHint.Cd();
                if (cd == null) return;
                bool over = Unity3DHelper.IsOverInterface();
                if (TargetTypeExtension.IsActionHasCellTarget(_armed)) { Ground(cd, over); return; }
                int id = over ? 0 : Whom(cd);
                var target = id != 0 ? cd.GetCharacter(id) : null;
                Frame(target);
                Pulse();

                if (!Input.GetMouseButtonDown(0) || target == null) return;
                Ate();

                var skill = _armed;
                cd.SelectedCharacter = target;
                if (!Chase(skill))
                {
                    var verdict = Check(skill);
                    if (Broke(verdict)) { Disarm(); if (!Topup(skill, verdict)) Hand(skill); return; }
                    if (verdict != EQuickButtonValidationResult.Success)
                    {
                        Refuse(skill, verdict);
                        return;
                    }
                }
                Disarm();
                Fire(skill);
            }
            catch (Exception e) { Plugin.Caught(_tag + " target: " + e.Message); }
        }

        private static bool Wants(IQuickButton skill)
        {
            var kind = skill.Target;
            return kind == ETargetType.TARGET_ANY_PLAYER_CELL || kind == ETargetType.TARGET_ENEMY_CELL
                || kind == ETargetType.TARGET_ALLY_CELL;
        }

        private static HexGridControl Pad()
        {
            if (_pad != null) return _pad;
            if (Time.unscaledTime < _padAt) return null;
            _padAt = Time.unscaledTime + 0.25f;
            try { _pad = UnityEngine.Object.FindObjectOfType<HexGridControl>(); }
            catch (Exception e) { Plugin.Caught("[aim] battlefield: " + e.Message); }
            return _pad;
        }

        private static Transform Rig()
        {
            if (_rig == null)
            {
                if (Time.unscaledTime < _rigAt) return null;
                _rigAt = Time.unscaledTime + 0.25f;
                try { _rig = UnityEngine.Object.FindObjectOfType<CameraControl>(); }
                catch (Exception e) { Plugin.Caught("[aim] camera: " + e.Message); }
                if (_rig == null) return null;
            }
            if (!_gridAsked)
            {
                _gridAsked = true;
                _gridProp = AccessTools.Property(typeof(BaseUserInput), "gridTransform");
                if (_gridProp == null) Plugin.Trace("[aim] game has no gridTransform, computing hex from the battlefield only");
            }
            if (_gridProp == null) return null;
            try { return _gridProp.GetValue(_rig) as Transform; }
            catch (Exception e) { Plugin.Caught("[aim] combat grid: " + e.Message); return null; }
        }

        internal static bool HexUnder(out OffsetCoord hex)
        {
            if (_padFrame == Time.frameCount) { hex = _padHex; return _padOk; }
            _padFrame = Time.frameCount;
            _padOk = Look(out _padHex);
            hex = _padHex;
            return _padOk;
        }

        internal static bool OnField(ICombatData cd, OffsetCoord hex)
        {
            var cells = cd != null ? cd.Cells : null;
            if (hex == null || cells == null) return false;
            int x = hex.clientX, y = hex.clientY;
            if (x < 0 || y < 0 || x >= cells.GetLength(0) || y >= cells.GetLength(1)) return false;
            return cells[x, y] != null;
        }

        private static bool Look(out OffsetCoord hex)
        {
            hex = default(OffsetCoord);
            try
            {
                Transform grid = null;
                Camera cam = null;
                var pad = Pad();
                if (pad != null) { grid = pad.transform; cam = pad.gridCamera; }
                if (grid == null) grid = Rig();
                if (cam == null) cam = Camera.main;
                if (grid == null || cam == null) return false;

                var ray = cam.ScreenPointToRay(Input.mousePosition);
                if (pad != null)
                {
                    int found = Physics.RaycastNonAlloc(ray, Beam, 1000f);
                    float near = float.MaxValue;
                    var spot = Vector3.zero;
                    bool got = false;
                    for (int i = 0; i < found; i++)
                    {
                        var hit = Beam[i];
                        if (hit.collider == null || hit.collider.gameObject != pad.gameObject || hit.distance >= near) continue;
                        near = hit.distance;
                        spot = hit.point;
                        got = true;
                    }
                    if (got)
                    {
                        hex = HexUtils.pixelToOffset(grid.InverseTransformPoint(spot));
                        return true;
                    }
                    if (!_padSaid)
                    {
                        _padSaid = true;
                        Plugin.Trace("[aim] ray missed the battlefield, computing hex from the plane");
                    }
                }

                var floor = new Plane(grid.up, grid.position);
                float along;
                if (!floor.Raycast(ray, out along)) return false;
                hex = HexUtils.pixelToOffset(grid.InverseTransformPoint(ray.GetPoint(along)));
                return true;
            }
            catch (Exception e) { Plugin.Caught("[aim] hex under mouse: " + e.Message); return false; }
        }

        private void ClearCell()
        {
            if (_cellPick != 0)
            {
                try { var cd = FighterHint.Cd(); if (cd != null) cd.ClearSelection(_cellPick); }
                catch (Exception e) { Plugin.Caught(_tag + " clear hex highlight: " + e.Message); }
                _cellPick = 0;
            }
            _cellSet = false;
        }

        private void Ground(ICombatData cd, bool over)
        {
            var skill = _armed;
            bool needChar = Wants(skill) && _first == null;
            if (needChar)
            {
                ClearCell();
                int id = over ? 0 : Whom(cd);
                var target = id != 0 ? cd.GetCharacter(id) : null;
                Frame(target);
                Pulse();
                if (!Input.GetMouseButtonDown(0) || target == null) return;
                Ate();
                cd.SelectedCharacter = target;
                _first = target;
                Plugin.Trace(_tag + " fighter " + target.Login + " picked, now the hex");
                return;
            }

            OffsetCoord hex;
            if (over || !HexUnder(out hex)) { ClearCell(); FlashLook.Hint(0); return; }
            if (!OnField(cd, hex))
            {
                ClearCell();
                FlashLook.Hint(0);
                if (Input.GetMouseButtonDown(0)) { Ate(); Plugin.Trace(_tag + " click outside the field ignored"); }
                return;
            }
            bool fits = Check(skill, hex) == EQuickButtonValidationResult.Success;
            FlashLook.Hint(fits ? 1 : 2);
            if (!_cellSet || !hex.Equals(_cell) || fits != _cellOk)
            {
                ClearCell();
                _cell = hex;
                _cellOk = fits;
                _cellSet = true;
                var paint = fits ? Fits : Wrong;
                try { _cellPick = cd.SetSelection(hex, 0, paint, true, true); }
                catch (Exception e) { Plugin.Caught("[aim] hex highlight: " + e.Message); }
            }
            if (!Input.GetMouseButtonDown(0)) return;
            Ate();
            if (!fits) { Refuse(skill, Check(skill, hex)); return; }
            Disarm();
            FireAt(skill, hex);
        }

        private void FireAt(IQuickButton skill, OffsetCoord hex)
        {
            try
            {
                Used[skill.Id] = Time.unscaledTime;
                _pollAt = 0f;
                Repaint();
                var ctrl = _ctrl ?? Controllers.Get<CombatButtonsController>();
                var confirm = AccessTools.Method(typeof(CombatButtonsController), "OnActionConfirmed");
                if (ctrl == null || confirm == null) return;
                confirm.Invoke(ctrl, new object[] { skill, hex });
                Plugin.Trace(_tag + " using " + skill.Id + " on hex");
            }
            catch (Exception e) { Plugin.Warn(_tag + " use on hex " + skill.Id + ": " + e.Message); }
        }

        private void Frame(AbstractCharacter target)
        {
            var cd = FighterHint.Cd();
            if (cd == null || target == null) { ClearHex(); FlashLook.Hint(0); return; }
            bool fits = Suits(_armed, target) && Why(_armed) == null;
            FlashLook.Hint(fits ? 1 : 2);
            var spot = target.HexGridPosition;
            if (_hexFor == target.UserId && _hexPick != 0 && _hexOk == fits && _hexAt.Equals(spot)) return;

            ClearHex();
            _hexFor = target.UserId;
            _hexAt = spot;
            _hexOk = fits;
            var paint = _hexOk ? Fits : Wrong;
            try { _hexPick = cd.SetSelection(spot, 0, paint, true, true); }
            catch (Exception e) { Plugin.Caught(_tag + " target hex: " + e.Message); }
            Glow(target);
        }

        private bool Suits(IQuickButton skill, AbstractCharacter target)
        {
            if (skill == null || target == null) return false;
            var cd = FighterHint.Cd();
            var me = cd != null ? cd.MyCharacter : null;
            if (me == null) return false;
            var need = skill.TargetCondition;
            if (need == ETargetCondition.CONDITION_ALIVE && target.Dead) return false;
            if (need == ETargetCondition.CONDITION_DEAD && !target.Dead) return false;
            bool mate = target.Team == me.Team;
            switch (skill.Target)
            {
                case ETargetType.TARGET_ENEMY:
                case ETargetType.TARGET_ENEMY_CELL:
                    return !mate;
                case ETargetType.TARGET_ALLY:
                case ETargetType.TARGET_ALLY_CELL:
                    return mate;
                case ETargetType.TARGET_ALLY_EXCEPT_SOURCE:
                    return mate && target.UserId != me.UserId;
                default:
                    return true;
            }
        }

        private void Glow(AbstractCharacter target)
        {
            if (ReferenceEquals(_lit, target)) return;
            Unglow();
            _lit = target;
        }

        private void Pulse()
        {
            if (_lit == null) return;
            try
            {
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                Tint(wave);
            }
            catch (Exception e) { Plugin.Caught(_tag + " model highlight: " + e.Message); }
        }

        private void Tint(float wave)
        {
            try
            {
                var holder = _lit.CharacterMeshRendererHolder;
                var skin = holder != null ? holder.MainRenderer : null;
                if (skin == null) return;
                if (_paint == null) _paint = new MaterialPropertyBlock();
                skin.GetPropertyBlock(_paint);
                var glow = new Color(0.25f + 0.2f * wave, 1f, 0.3f + 0.2f * wave, 1f);
                _paint.SetColor("_Color", glow);
                _paint.SetColor("_BaseColor", glow);
                _paint.SetColor("_TintColor", glow);
                _paint.SetColor("_EmissionColor", new Color(0.04f, 0.16f + 0.18f * wave, 0.06f, 1f));
                _paint.SetColor("_RimColor", glow);
                _paint.SetColor("_OutlineColor", glow);
                skin.SetPropertyBlock(_paint);
                _painted = skin;
            }
            catch (Exception e) { Plugin.Caught(_tag + " model tint: " + e.Message); }
        }

        private void Unglow()
        {
            if (_painted != null)
            {
                try { _painted.SetPropertyBlock(null); }
                catch (Exception e) { Plugin.Caught(_tag + " restore fighter material: " + e.Message); }
                _painted = null;
            }
            _lit = null;
        }

        private EQuickButtonValidationResult Check(IQuickButton skill)
        {
            return Check(skill, null);
        }

        private EQuickButtonValidationResult Check(IQuickButton skill, OffsetCoord hex)
        {
            if (skill == null) return EQuickButtonValidationResult.Success;
            try
            {
                var data = Controllers.User;
                if (data == null) return EQuickButtonValidationResult.Success;
                if (_spells)
                {
                    var book = Book();
                    var spellJudge = book != null ? book.Validator : null;
                    return spellJudge == null ? EQuickButtonValidationResult.Success : spellJudge.Validate(data, skill, hex);
                }
                var holder = Holder();
                var judge = holder != null ? holder.Validator : null;
                if (judge == null) return EQuickButtonValidationResult.Success;
                return judge.Validate(data, skill, hex);
            }
            catch (Exception e)
            {
                Plugin.Caught(_tag + " target check: " + e.Message);
                return EQuickButtonValidationResult.Success;
            }
        }

        private void Refuse(IQuickButton skill, EQuickButtonValidationResult verdict)
        {
            try
            {
                string key = QuickButtonValidationResultExtension.GetValidationMessage(skill, verdict);
                if (string.IsNullOrEmpty(key)) key = "combat.gui.combatbutton.disablecause.target_not_selected";
                AirMessageScript.ShowErrorNotification(key);
                Plugin.Trace(_tag + " target not valid: " + verdict);
            }
            catch (Exception e) { Plugin.Caught(_tag + " target refusal: " + e.Message); }
        }

        private void ClearHex()
        {
            Unglow();
            if (_hexPick == 0) { _hexFor = 0; return; }
            try
            {
                var cd = FighterHint.Cd();
                if (cd != null) cd.ClearSelection(_hexPick);
            }
            catch (Exception e) { Plugin.Caught(_tag + " clear hex: " + e.Message); }
            _hexPick = 0;
            _hexFor = 0;
        }

        private void Point(bool on)
        {
            try
            {
                if (!on) { Pointer.Plain(); return; }
                if (_cursor == null) _cursor = Crosshair();
                if (_cursor != null) Cursor.SetCursor(_cursor, new Vector2(15f, 15f), CursorMode.Auto);
            }
            catch (Exception e) { Plugin.Caught(_tag + " cursor: " + e.Message); }
        }

        private Texture2D Crosshair()
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            var clear = new Color(0f, 0f, 0f, 0f);
            var gold = WardrobeLook.Accent;
            var dark = new Color(WardrobeLook.Field.r, WardrobeLook.Field.g, WardrobeLook.Field.b, 0.95f);
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float dx = x - 15.5f, dy = y - 15.5f;
                    float far = Mathf.Sqrt(dx * dx + dy * dy);
                    bool ring = far > 8.5f && far < 11.5f;
                    bool edge = far > 7.5f && far <= 8.5f || far >= 11.5f && far < 12.5f;
                    bool cross = far < 6f && (Mathf.Abs(dx) < 1.2f || Mathf.Abs(dy) < 1.2f);
                    tex.SetPixel(x, y, ring || cross ? gold : edge ? dark : clear);
                }
            tex.Apply();
            return tex;
        }

        private void Disarm()
        {
            _armed = null;
            _first = null;
            Point(false);
            ClearHex();
            ClearCell();
            if (_stopGo != null) _stopGo.SetActive(false);
            foreach (var pair in Live)
                if (pair.Value.Mark != null) pair.Value.Mark.enabled = false;
        }

        private void Arm(IQuickButton skill)
        {
            foreach (var other in Lists)
                if (!ReferenceEquals(other, this) && other._armed != null) other.Disarm();
            _armed = skill;
            Point(true);
            foreach (var pair in Live)
                if (pair.Value.Mark != null) pair.Value.Mark.enabled = pair.Key == skill.Id;
        }

        private void Fire(IQuickButton skill)
        {
            try
            {
                Used[skill.Id] = Time.unscaledTime;
                _pollAt = 0f;
                Repaint();
                var ctrl = _ctrl ?? Controllers.Get<CombatButtonsController>();
                if (ctrl == null) return;
                var confirm = AccessTools.Method(typeof(CombatButtonsController), "OnActionConfirmed");
                if (confirm == null) return;
                confirm.Invoke(ctrl, new object[] { skill, null });
                Plugin.Trace(_tag + " using " + skill.Id);
            }
            catch (Exception e) { Plugin.Warn(_tag + " use " + skill.Id + ": " + e.Message); }
        }

        private IQuickButton Skill(int id)
        {
            try
            {
                if (_spells) { var book = Book(); return book == null ? null : book.GetButton(id) as IQuickButton; }
                if (_potions && Shelf(id) < 0) return null;
                var holder = Holder();
                return holder == null ? null : holder.GetButton(id);
            }
            catch (Exception e) { Plugin.Caught(_tag + " skill " + id + ": " + e.Message); return null; }
        }
    }
}
