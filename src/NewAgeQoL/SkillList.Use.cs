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
        private bool Twice(int id)
        {
            float now = Time.unscaledTime;
            bool twice = id == _tapId && now - _tapAt <= TapGap;
            _tapId = id;
            _tapAt = twice ? -10f : now;
            return twice;
        }

        private bool Single(IQuickButton skill)
        {
            if (skill == null || _things) return false;
            if (Chase(skill) || Summon(skill)) return false;
            var at = skill.Target;
            return at == ETargetType.TARGET_ANY_PLAYER || at == ETargetType.TARGET_ENEMY
                || at == ETargetType.TARGET_ALLY || at == ETargetType.TARGET_ALLY_EXCEPT_SOURCE
                || at == ETargetType.TARGET_ANY_PLAYER_CELL || at == ETargetType.TARGET_ENEMY_CELL
                || at == ETargetType.TARGET_ALLY_CELL || at == ETargetType.TARGET_CELL;
        }

        private void AtChosen(IQuickButton skill)
        {
            try
            {
                if (skill == null) return;
                string why = Why(skill);
                if (!Soft(why)) { Plugin.Trace(_tag + " not allowed on selected: " + why); return; }
                var cd = FighterHint.Cd();
                var chosen = cd != null ? cd.SelectedCharacter : null;
                if (chosen == null || chosen.UserId == 0)
                {
                    try { AirMessageScript.ShowErrorNotification("combat.gui.combatbutton.disablecause.target_not_selected"); }
                    catch (Exception e) { Plugin.Caught(_tag + " target message: " + e.Message); }
                    Plugin.Trace(_tag + " double click: no fighter selected");
                    return;
                }
                bool cell = TargetTypeExtension.IsActionHasCellTarget(skill);
                var hex = chosen.HexGridPosition;
                var verdict = cell ? Check(skill, hex) : Check(skill);
                if (Broke(verdict)) { Disarm(); if (!Topup(skill, verdict)) Hand(skill); return; }
                if (verdict != EQuickButtonValidationResult.Success) { Refuse(skill, verdict); return; }
                Disarm();
                Plugin.Trace(_tag + " double click on selected " + chosen.UserId + (cell ? ", on its hex" : ""));
                if (cell) FireAt(skill, hex);
                else Fire(skill);
            }
            catch (Exception e) { Plugin.Warn(_tag + " double click: " + e.Message); }
        }

        private bool Focused(IQuickButton skill)
        {
            if (!_tricks || !Focus.Is(skill)) return false;
            bool took = Focus.Click(skill);
            _pollAt = 0f;
            if (_tipFor == skill.Id) Fill(skill.Id);
            return took;
        }

        private void Tap(IQuickButton skill)
        {
            try
            {
                if (skill == null) return;
                if ((_tricks || _spells) && (!SideButtons.InCombat() || Spectate.Peeking))
                {
                    Plugin.Trace(_tag + " key " + skill.Id + " outside own combat ignored");
                    return;
                }
                if (Focused(skill)) return;
                bool twice = Twice(skill.Id);
                bool single = Single(skill);
                if (Plugin.CfgVerbose != null && Plugin.CfgVerbose.Value)
                    Plugin.Trace(_tag + " key " + skill.Id + (twice ? ", second press" : ", first press")
                        + ", target " + skill.Target + ", on selected " + single
                        + ", armed " + (_armed != null ? _armed.Id.ToString() : "none"));
                if (twice && single) { AtChosen(skill); return; }
                Pick(skill);
            }
            catch (Exception e) { Plugin.Warn(_tag + " press " + skill.Id + ": " + e.Message); }
        }

        private void Pick(IQuickButton skill)
        {
            try
            {
                if (skill == null) return;
                if (_armed != null && _armed.Id == skill.Id) { Disarm(); return; }
                if (TargetTypeExtension.IsActionHasCellTarget(skill)) { Arm(skill); return; }
                if (Chase(skill))
                {
                    Disarm();
                    bool off = skill.Id == DodgesButtonStateHolder.HantingOffButtonId;
                    if (off || skill.Target == ETargetType.TARGET_SOURCE) { Fire(skill); return; }
                    var cd = FighterHint.Cd();
                    var chosen = cd != null ? cd.SelectedCharacter : null;
                    if (chosen == null || chosen.UserId == 0)
                    {
                        try { AirMessageScript.ShowErrorNotification("combat.gui.combatbutton.disablecause.target_not_selected"); }
                        catch (Exception e) { Plugin.Caught(_tag + " target message: " + e.Message); }
                        Plugin.Trace(_tag + " pursuit: no fighter selected");
                        return;
                    }
                    Plugin.Trace(_tag + " pursuit on selection: " + chosen.UserId);
                    Fire(skill);
                    return;
                }
                if (_things && skill.Id < 0) { Hand(skill); return; }
                if (_things && skill.Target == ETargetType.TARGET_SOURCE) { Fire(skill); return; }
                if (ByHand(skill)) { Arm(skill); return; }
                if (_spells && skill.Target != ETargetType.TARGET_SOURCE) { Arm(skill); return; }
                if (Native)
                {
                    var verdict = Check(skill);
                    if (verdict != EQuickButtonValidationResult.Success && !Broke(verdict)) { Refuse(skill, verdict); return; }
                    if (Broke(verdict) && Topup(skill, verdict)) return;
                    Hand(skill);
                    return;
                }
                if (skill.Target == ETargetType.TARGET_SOURCE) { Disarm(); Fire(skill); return; }
                if (_armed != null && _armed.Id == skill.Id) { Disarm(); return; }
                Arm(skill);
            }
            catch (Exception e) { Plugin.Warn(_tag + " pick " + skill.Id + ": " + e.Message); }
        }

        private static bool Counter(IQuickButton skill)
        {
            return skill != null && skill.Id == DodgeConsts.DODGE_COUNTER_DODGE;
        }

        private bool Soft(string why)
        {
            return why == null || why == Sending || (Native && why == Poor);
        }

        private bool Topup(IQuickButton skill, EQuickButtonValidationResult verdict)
        {
            if (verdict != EQuickButtonValidationResult.NotEnoughExpowerCanBuy || skill == null) return false;
            try
            {
                var mine = this;
                DialogFactory.ShowPriceConfirmMessageBox(
                    "messages.confirmsprice.buyexpowerincombat.caption", null,
                    delegate (EMessageBoxResult answer)
                    {
                        if (answer != EMessageBoxResult.MB_OK) return;
                        _paid = skill;
                        mine.Paid();
                        NetworkConnection.Instance.SendRequest(new BuyExpowerInCombatRequest());
                    },
                    EPriceKey.ExpowerMax, "messages.confirmsprice.buyexpowerincombat.buyexpower");
                Plugin.Trace(_tag + " low on charges, opened refill for " + skill.Id);
                return true;
            }
            catch (Exception e) { Plugin.Caught(_tag + " refill: " + e.Message); return false; }
        }

        private void Paid()
        {
            if (_onPaid) return;
            var nc = NetworkConnection.Instance;
            if (nc == null) return;
            _onPaid = true;
            nc.AddAfterMessageListener(318, Bought);
        }

        private void Bought(object message)
        {
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc != null) nc.RemoveAfterMessageListener(318, Bought);
                _onPaid = false;
                var skill = _paid;
                _paid = null;
                if (skill == null) return;
                Plugin.Trace(_tag + " charges bought, using " + skill.Id);
                Hand(skill);
            }
            catch (Exception e) { Plugin.Caught(_tag + " after refill: " + e.Message); }
        }

        private static bool Broke(EQuickButtonValidationResult verdict)
        {
            return verdict == EQuickButtonValidationResult.NotEnoughExpower
                || verdict == EQuickButtonValidationResult.NotEnoughExpowerCanBuy;
        }

        private bool ByHand(IQuickButton skill)
        {
            if (!_tricks || skill == null) return false;
            var at = skill.Target;
            return at == ETargetType.TARGET_ENEMY || at == ETargetType.TARGET_ALLY
                || at == ETargetType.TARGET_ANY_PLAYER || at == ETargetType.TARGET_ALLY_EXCEPT_SOURCE;
        }

        private bool Chase(IQuickButton skill)
        {
            if (!_tricks || skill == null) return false;
            return skill.Id == DodgesButtonStateHolder.HantingOnButtonId
                || skill.Id == DodgesButtonStateHolder.HantingOffButtonId;
        }

        private bool Summon(IQuickButton skill)
        {
            if (!_tricks || skill == null) return false;
            int id = skill.Id;
            return id == DodgeConsts.DODGE_SUMMON_1 || id == DodgeConsts.DODGE_SUMMON_2
                || id == DodgeConsts.DODGE_SUMMON_3 || id == DodgeConsts.DODGE_GENERAL_SUMMON;
        }

        private void Hand(IQuickButton skill)
        {
            try
            {
                var ctrl = _ctrl ?? Controllers.Get<CombatButtonsController>();
                if (ctrl == null) return;
                Used[skill.Id] = Time.unscaledTime;
                _pollAt = 0f;
                string name = _things ? "ActivateUsedThingsButtonHandler" : _spells ? "ActivateSpellButtonHandler" : "ActivateDodgeButtonHandler";
                var call = AccessTools.Method(typeof(CombatButtonsController), name);
                if (call == null) { Plugin.Trace(_tag + " game has no " + name); return; }
                call.Invoke(ctrl, new object[] { skill.Id });
                Plugin.Trace(_tag + " handed to game " + skill.Id);
            }
            catch (Exception e) { Plugin.Warn(_tag + " use " + skill.Id + ": " + e.Message); }
        }

        private void Slot(IQuickButton skill)
        {
            var go = new GameObject("skill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(_cells, false);

            var frame = go.GetComponent<Image>();
            int shelf = _potions ? Shelf(skill.Id) : -1;
            frame.color = shelf >= 0 ? Color.Lerp(WardrobeLook.Card, ShelfPaints[shelf], 0.3f) : WardrobeLook.Card;
            frame.sprite = _tricks ? OnlineWindow.Disc() : OnlineWindow.Rounded(6);
            frame.type = _tricks ? Image.Type.Simple : Image.Type.Sliced;

            var edge = go.GetComponent<Outline>();
            edge.enabled = !_tricks;
            edge.effectColor = WardrobeLook.FieldEdge;
            edge.effectDistance = new Vector2(2f, -2f);

            var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(go.transform, false);
            float inset = shelf >= 0 ? 2f : 4f;
            OnlineWindow.Place((RectTransform)iconGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(inset, inset), new Vector2(-inset, -inset));
            var icon = iconGo.GetComponent<Image>();
            icon.sprite = AtlasUtils.GetQuickButtonSprite(skill);
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var dimGo = new GameObject("dim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)dimGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var dim = dimGo.GetComponent<Image>();
            dim.color = new Color(WardrobeLook.Field.r, WardrobeLook.Field.g, WardrobeLook.Field.b, 0.55f);
            dim.sprite = OnlineWindow.Rounded(6);
            dim.type = Image.Type.Sliced;
            dim.raycastTarget = false;

            var coolGo = new GameObject("cool", typeof(RectTransform), typeof(Image));
            coolGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)coolGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var cool = coolGo.GetComponent<Image>();
            cool.sprite = OnlineWindow.Rounded(6);
            cool.color = new Color(0f, 0f, 0f, 0.62f);
            cool.type = Image.Type.Filled;
            cool.fillMethod = Image.FillMethod.Radial360;
            cool.fillOrigin = (int)Image.Origin360.Top;
            cool.fillClockwise = false;
            cool.fillAmount = 0f;
            cool.raycastTarget = false;
            cool.enabled = false;

            var count = OnlineWindow.Label(go.transform, "", 13, FontStyle.Bold, WardrobeLook.Bright);
            count.alignment = TextAnchor.LowerRight;
            count.horizontalOverflow = HorizontalWrapMode.Overflow;
            count.raycastTarget = false;
            var shadow = count.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.effectDistance = new Vector2(1f, -1f);
            OnlineWindow.Place(count.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-3f, -2f));
            count.enabled = false;

            var watch = go.AddComponent<HoverWatch>();
            int who = skill.Id;
            var where = (RectTransform)go.transform;
            watch.OnEnter = () => { if (!_arrange) ShowTip(who, where); };
            watch.OnExit = HideTip;

            var markGo = new GameObject("armed", typeof(RectTransform), typeof(Image), typeof(Outline));
            markGo.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)markGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-2f, -2f), new Vector2(2f, 2f));
            var mark = markGo.GetComponent<Image>();
            mark.color = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, _tricks ? 0.20f : 0.22f);
            mark.sprite = _tricks ? OnlineWindow.Disc() : OnlineWindow.Rounded(6);
            mark.type = _tricks ? Image.Type.Simple : Image.Type.Sliced;
            mark.raycastTarget = false;
            var markEdge = markGo.GetComponent<Outline>();
            markEdge.enabled = !_tricks;
            markEdge.effectColor = WardrobeLook.Accent;
            markEdge.effectDistance = new Vector2(2f, -2f);
            mark.enabled = false;

            var button = go.GetComponent<Button>();
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.35f, 1.35f, 1.35f, 1f);
            colors.pressedColor = new Color(2.6f, 2.2f, 1.6f, 1f);
            colors.fadeDuration = 0f;
            button.colors = colors;
            var shot = skill;
            var quick = go.AddComponent<EventTrigger>();
            var tap = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            tap.callback.AddListener(data =>
            {
                var point = data as PointerEventData;
                if (point != null && point.button != PointerEventData.InputButton.Left) return;
                if (_arrange) return;
                if (Focused(shot)) return;
                if (!button.interactable) return;
                Pick(shot);
            });
            quick.triggers.Add(tap);
            if (_spells)
            {
                Spots[go.transform] = skill.Id;
                var sprite = icon.sprite;
                var lift = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
                lift.callback.AddListener(data => Lift(shot.Id, sprite, data as PointerEventData));
                quick.triggers.Add(lift);
                var carry = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
                carry.callback.AddListener(data => Carry(data as PointerEventData));
                quick.triggers.Add(carry);
                var land = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
                land.callback.AddListener(data => Land(data as PointerEventData));
                quick.triggers.Add(land);
            }

            var left = OnlineWindow.Label(go.transform, "", 16, FontStyle.Bold, WardrobeLook.Bright);
            left.alignment = TextAnchor.MiddleCenter;
            left.raycastTarget = false;
            var leftEdge = left.gameObject.AddComponent<Outline>();
            leftEdge.effectColor = new Color(0f, 0f, 0f, 0.95f);
            leftEdge.effectDistance = new Vector2(1.5f, -1.5f);
            OnlineWindow.Place(left.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            left.enabled = false;

            Image lit = null;
            if (_tricks)
            {
                var ringGo = new GameObject("ring", typeof(RectTransform), typeof(Image));
                ringGo.transform.SetParent(go.transform, false);
                OnlineWindow.Place((RectTransform)ringGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                var ring = ringGo.GetComponent<Image>();
                ring.sprite = OnlineWindow.Ring();
                ring.color = new Color32(150, 170, 190, 90);
                ring.raycastTarget = false;
                ringGo.transform.SetAsLastSibling();

                if (Focus.Is(skill))
                {
                    var litGo = new GameObject("focus", typeof(RectTransform), typeof(Image));
                    litGo.transform.SetParent(go.transform, false);
                    OnlineWindow.Place((RectTransform)litGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(1f, 1f), new Vector2(-1f, -1f));
                    lit = litGo.GetComponent<Image>();
                    lit.sprite = Focus.Glow();
                    lit.color = new Color(WardrobeLook.Accent.r, WardrobeLook.Accent.g, WardrobeLook.Accent.b, 0.3f);
                    lit.raycastTarget = false;
                    litGo.AddComponent<FocusPulse>();
                    litGo.transform.SetSiblingIndex(coolGo.transform.GetSiblingIndex() + 1);
                    litGo.SetActive(false);
                }
            }

            Live[skill.Id] = new Cell { Icon = icon, Dim = dim, Cool = cool, Left = left, Count = count, Edge = edge, Press = button, Mark = mark, Lit = lit };
        }
    }
}
