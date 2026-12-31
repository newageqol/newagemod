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
        internal static void PhaseOver()
        {
            try
            {
                var cd = GameState.Combat();
                _overFight = cd;
                _overRound = cd != null ? cd.RoundNum : -1;
                Journal.Seldom("[skills] phase ended in round " + _overRound + ", buttons stay active");
            }
            catch (Exception e) { Journal.Caught("[skills] phase end: " + e.Message); }
        }

        private static bool Over()
        {
            if (_overRound < 0) return false;
            var cd = GameState.Combat();
            if (cd != null && ReferenceEquals(cd, _overFight) && cd.RoundNum == _overRound) return true;
            if (cd == null || !ReferenceEquals(cd, _overFight)) { _overFight = null; _overRound = -1; }
            return false;
        }

        private static bool Late
        {
            get { return Over(); }
        }

        internal string Why(IQuickButton skill)
        {
            if (skill == null) return null;
            if (Chase(skill)) return null;
            float used;
            if (Used.TryGetValue(skill.Id, out used) && Time.unscaledTime - used < (_tricks ? 0f : _things ? 0.08f : 0.15f)) return Sending;
            var cd = GameState.Combat();
            if (Fallen(cd)) return Lang.T("персонаж погиб");
            bool late = Late;
            if (Strike.Calculating) return Lang.T("идёт расчёт раунда");
            if (!late && cd != null && cd.RoundType != RoundType.WALK_ROUND && cd.RoundType != RoundType.COMBAT_ROUND) return Lang.T("идёт расчёт раунда");
            if (cd != null && !QuickButtonHelper.CheckRoundType(skill, cd.RoundType)) return OffPhase;
            if (!skill.Enabled && !late) return string.IsNullOrEmpty(skill.DisableCause) ? Lang.T("недоступно") : skill.DisableCause;
            if (!_things)
            {
                if (Cooling(skill)) return Lang.T("перезарядка");
                if (!skill.CanActivate && !late) return Lang.T("перезарядка");
            }
            if (_spells && cd != null)
            {
                string spent = Spent(skill, cd);
                if (spent != null) return spent;
            }
            var me = cd != null ? cd.MyCharacter : null;
            var ind = me != null ? me.Indicators : null;
            if (ind == null) return null;
            if (skill.StaminaCost > ind.CurrentStamina) return Lang.T("не хватает энергии");
            if (skill.ManaCost > ind.CurrentMana && !ManaFree()) return Lang.T("не хватает маны");
            if (skill.ExpowerCost > ind.CurrentExpower) return Poor;
            return null;
        }

        private bool ManaFree()
        {
            if (!_spells) return false;
            var book = Book();
            var judge = book != null ? book.Validator as SpellButtonUsageValidator : null;
            return judge != null && !judge.NeedVerifyManaInCombat;
        }

        private static bool Fallen(ICombatData cd)
        {
            if (cd == null || !GameState.InCombat()) return false;
            var me = cd.MyCharacter;
            return me != null && me.Dead;
        }

        private static string Spent(IQuickButton skill, ICombatData cd)
        {
            try
            {
                var spell = skill as Spell;
                var units = cd.TimeUnitsManager;
                if (spell == null || units == null) return null;
                switch (units.CanCastSpell(spell, cd.RoundType))
                {
                    case EQuickButtonValidationResult.AlreadyCastSpell: return Lang.T("в этой фазе заклинание уже было");
                    case EQuickButtonValidationResult.NotEnoughActionPoints: return Lang.T("не хватает очков действия");
                    default: return null;
                }
            }
            catch { return null; }
        }

        internal static bool SpellReady(int id)
        {
            try
            {
                if (!GameState.InCombat() || Spectate.Peeking) return true;
                var skill = Spells.Skill(id);
                return skill == null || Spells.Soft(Spells.Why(skill));
            }
            catch { return true; }
        }

        private void Listen()
        {
            if (_listening) return;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return;
                nc.RemoveMessageListener(ResponseConsts.DYNAMIC_HINT_RESPONSE, OnHint);
                nc.AddMessageListener(ResponseConsts.DYNAMIC_HINT_RESPONSE, OnHint);
                nc.RemoveMessageListener(ResponseConsts.GET_ACTION_EFFECT_DESCRIPTION_RESPONSE, OnEffect);
                nc.AddMessageListener(ResponseConsts.GET_ACTION_EFFECT_DESCRIPTION_RESPONSE, OnEffect);
                _listening = true;
            }
            catch (Exception e) { Journal.Caught(_tag + " hint listener: " + e.Message); }
        }

        private void OnHint(object message)
        {
            try
            {
                var answer = message as DynamicHintResponseMessage;
                if (answer == null || answer.Request == null || answer.Request.HintType != (int)HintKind) return;
                int id = answer.Request.Id;
                var skill = Skill(id);
                string raw = skill != null ? skill.Description : null;
                if (string.IsNullOrEmpty(raw)) return;
                var effect = answer.ActionEffectMessage;
                string made = DynamicHintHelper.PrepareActionDescription(raw, effect);
                if (effect != null)
                {
                    int items = effect.ActionEffectItems != null ? effect.ActionEffectItems.Count : 0;
                    int texts = effect.TextItems != null ? effect.TextItems.Count : 0;
                    if (Options.Verbose != null && Options.Verbose.Value)
                        Journal.Trace(_tag + " hint " + id + ": effects " + items + ", lines " + texts
                            + (texts > 0 ? " [" + string.Join(" | ", effect.TextItems.ToArray()) + "]" : "")
                            + ", result: " + made);
                    if (items == 0 && texts > 0 && made.IndexOf(effect.TextItems[0], StringComparison.Ordinal) < 0)
                        made = made + "\n" + string.Join(", ", effect.TextItems.ToArray());
                }
                else Journal.Trace(_tag + " hint " + id + ": no effect, result: " + made);
                Told[id] = made;
                if (_tipFor == id) Fill(id);
            }
            catch (Exception e) { Journal.Caught(_tag + " description: " + e.Message); }
        }

        private EHintType HintKind => _things ? EHintType.THING : _tricks ? EHintType.DODGE : _spells ? EHintType.SPELL : EHintType.SKILL;

        private int Aimed(IQuickButton skill)
        {
            var cd = GameState.Combat();
            if (cd == null || skill == null) return 0;
            var me = cd.MyCharacter;
            var picked = cd.SelectedCharacter;
            int mine = me != null ? me.UserId : 0;
            switch (skill.Target)
            {
                case ETargetType.TARGET_SOURCE:
                case ETargetType.TARGET_CELL:
                case ETargetType.TARGET_SOURCE_CELL:
                    return mine;
                case ETargetType.TARGET_ANY_PLAYER:
                case ETargetType.TARGET_ENEMY:
                case ETargetType.TARGET_ALLY:
                case ETargetType.TARGET_ALLY_EXCEPT_SOURCE:
                case ETargetType.TARGET_ANY_PLAYER_CELL:
                case ETargetType.TARGET_ENEMY_CELL:
                case ETargetType.TARGET_ALLY_CELL:
                    return picked != null ? picked.UserId : mine;
                default:
                    return mine;
            }
        }

        private void AskFirm(int id)
        {
            var skill = Skill(id);
            if (skill == null) return;
            int who = Aimed(skill);
            string key = id + ":" + who;
            float last;
            if (Sent.TryGetValue(key, out last) && Time.unscaledTime - last < 2f) return;
            Sent[key] = Time.unscaledTime;
            try
            {
                Listen();
                var nc = NetworkConnection.Instance;
                if (nc != null && nc.IsConnected()) nc.SendRequest(new GetActionEffectDescriptionRequest(skill.QuickButtonType, id, who));
            }
            catch (Exception e) { Journal.Caught(_tag + " effect request " + id + ": " + e.Message); }
        }

        private void OnEffect(object message)
        {
            try
            {
                var answer = message as GetActionEffectDescriptionResponseMessage;
                if (answer == null) return;
                var skill = Skill(answer.ButtonId);
                if (skill == null || (int)skill.QuickButtonType != answer.ButtonType) return;
                string raw = skill.Description;
                if (string.IsNullOrEmpty(raw)) return;
                string made = DynamicHintHelper.PrepareActionDescription(raw, answer.ActionEffectMessage);
                if (string.IsNullOrEmpty(made)) return;
                Firm[answer.ButtonId] = made;
                Journal.Fresh(_tag + " effect " + answer.ButtonId + ": " + made);
                if (_tipFor == answer.ButtonId) Fill(answer.ButtonId);
            }
            catch (Exception e) { Journal.Caught(_tag + " effect: " + e.Message); }
        }

        private void AskTold(int id)
        {
            if (Told.ContainsKey(id) || !Asked.Add(id)) return;
            try
            {
                Listen();
                var nc = NetworkConnection.Instance;
                if (nc != null && nc.IsConnected()) nc.SendRequest(new DynamicHintRequest(HintKind, id, 0));
            }
            catch (Exception e) { Journal.Caught(_tag + " description request " + id + ": " + e.Message); }
        }

        private string Phase(int phase)
        {
            if (phase == 1) return Lang.T("фаза перемещения");
            if (phase == 2) return Lang.T("фаза боя");
            if (phase == 3) return Lang.T("любая фаза");
            return "";
        }

        private string Costs(IQuickButton skill)
        {
            var parts = new List<string>();
            if (skill.ManaCost > 0) parts.Add(Lang.F("мана {0}", skill.ManaCost));
            if (skill.StaminaCost > 0) parts.Add(Lang.F("энергия {0}", skill.StaminaCost));
            if (skill.ExpowerCost > 0) parts.Add(Lang.F("стоимость {0}", skill.ExpowerCost));
            if (skill.Count > 0) parts.Add(_things ? Lang.F("количество {0}", skill.Count) : Lang.F("зарядов {0}", skill.Count));
            if (skill.Recharge > 0 && skill.Recharge < 100 && !Summon(skill)) parts.Add(Lang.F("перезарядка {0}", skill.Recharge));
            return string.Join(", ", parts.ToArray());
        }

        private void ShowTip(int id, RectTransform near)
        {
            try
            {
                _tipFor = id;
                AskTold(id);
                AskFirm(id);
                if (_tipGo == null) BuildTip();
                if (_tipGo == null) return;
                Fill(id);
                _tipGo.SetActive(true);

                var corners = new Vector3[4];
                near.GetWorldCorners(corners);
                var point = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
                var root = (RectTransform)_canvasGo.transform;
                Vector2 spot;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out spot))
                {
                    var trt = (RectTransform)_tipGo.transform;
                    if (_tricks || _potions)
                    {
                        trt.pivot = new Vector2(0f, 0f);
                        trt.anchoredPosition = new Vector2(spot.x, spot.y + near.rect.height + 8f);
                    }
                    else if (_things)
                    {
                        trt.pivot = new Vector2(1f, 1f);
                        trt.anchoredPosition = new Vector2(spot.x - 8f, spot.y + near.rect.height);
                    }
                    else
                    {
                        trt.pivot = new Vector2(1f, 1f);
                        trt.anchoredPosition = new Vector2(spot.x + near.rect.width, spot.y - 6f);
                    }
                    Inside(trt, root);
                }
            }
            catch (Exception e) { Journal.Caught(_tag + " hint " + id + ": " + e.Message); }
        }

        private static void Inside(RectTransform tip, RectTransform root)
        {
            try
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(tip);
                var size = tip.rect.size;
                if (size.x < 1f || size.y < 1f) return;
                float halfWide = root.rect.width * 0.5f;
                float halfHigh = root.rect.height * 0.5f;
                float floor = -halfHigh + 6f;
                var spot = tip.anchoredPosition;
                float left = spot.x - size.x * tip.pivot.x;
                float low = spot.y - size.y * tip.pivot.y;
                if (left + size.x > halfWide - 6f) left = halfWide - 6f - size.x;
                if (left < -halfWide + 6f) left = -halfWide + 6f;
                if (low + size.y > halfHigh - 6f) low = halfHigh - 6f - size.y;
                if (low < floor) low = floor;
                tip.anchoredPosition = new Vector2(left + size.x * tip.pivot.x, low + size.y * tip.pivot.y);
            }
            catch (Exception e) { Journal.Caught("[hint] position: " + e.Message); }
        }

        internal static string Spoken(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf(' ') >= 0 || text.IndexOf('.') <= 0) return text;
            try
            {
                string said = ResourceStrings.GetString(text);
                return string.IsNullOrEmpty(said) || said == text ? text : said;
            }
            catch { return text; }
        }

        private void Fill(int id)
        {
            if (_tipText == null) return;
            var skill = Skill(id);
            var text = new StringBuilder();
            string name = skill != null && !string.IsNullOrEmpty(skill.Name) ? Spoken(skill.Name) : "";
            text.Append("<b><color=#e2b85c>").Append(name).Append("</color></b>");
            string mark = _things ? null : _tricks ? "trick" : _spells ? "spell" : "skill";
            string bind = mark == null ? "" : Hotkeys.Tail(mark + ":" + id);
            if (bind.Length > 0) text.Append("<color=#a8c4ea>").Append(bind).Append("</color>");
            if (_tricks && Focus.Is(skill))
                text.Append("\n<color=#e2b85c>").Append(Focus.Hint(Hotkeys.Of(mark + ":" + id))).Append("</color>\n");
            string block = Reason(id);
            if (block != null && block != OffPhase) text.Append("\n<color=#f07a6e>").Append(Lang.T(block)).Append("</color>");
            if (skill != null)
            {
                string phase = _things || _spells ? "" : Phase(skill.Phase);
                if (phase.Length > 0) text.Append("\n<color=#acb3bd>").Append(phase).Append("</color>");
                string cost = Costs(skill);
                if (cost.Length > 0) text.Append("\n<color=#d6dae0>").Append(cost).Append("</color>");
                string luck = Luck(skill);
                if (luck.Length > 0) text.Append("\n").Append(luck);
                string told, firm;
                string plain = Spoken(skill.Description);
                string body = Firm.TryGetValue(id, out firm) ? firm
                    : Told.TryGetValue(id, out told) ? told : plain;
                if (!string.IsNullOrEmpty(body)) text.Append("\n\n").Append(body.Trim());
            }
            _tipText.text = text.ToString();
        }

        private string Reason(int id)
        {
            Cell cell;
            return Live.TryGetValue(id, out cell) ? cell.Block : null;
        }

        private void HideTip()
        {
            _tipFor = 0;
            if (_tipGo != null) _tipGo.SetActive(false);
        }

        private void BuildTip()
        {
            if (_canvasGo == null) return;
            _tipGo = new GameObject("tip", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(ContentSizeFitter), typeof(VerticalLayoutGroup), typeof(CanvasGroup));
            _tipGo.transform.SetParent(_canvasGo.transform, false);
            var trt = (RectTransform)_tipGo.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(1f, 1f);

            var back = _tipGo.GetComponent<Image>();
            back.color = Theme.Popup;
            back.sprite = Ui.Rounded(8);
            back.type = Image.Type.Sliced;
            back.raycastTarget = false;

            var edge = _tipGo.GetComponent<Outline>();
            edge.effectColor = Theme.Edge;
            edge.effectDistance = new Vector2(1f, -1f);

            var veil = _tipGo.GetComponent<CanvasGroup>();
            veil.blocksRaycasts = false;
            veil.interactable = false;

            var lift = _tipGo.AddComponent<Canvas>();
            lift.overrideSorting = true;
            lift.sortingOrder = 29000;

            var box = _tipGo.GetComponent<VerticalLayoutGroup>();
            box.padding = new RectOffset(10, 10, 8, 8);
            box.childControlWidth = true;
            box.childControlHeight = true;
            box.childForceExpandWidth = true;
            box.childForceExpandHeight = false;

            var fit = _tipGo.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            trt.sizeDelta = new Vector2(320f, 60f);

            _tipText = Ui.Label(_tipGo.transform, "", 14, FontStyle.Normal, Theme.Bright);
            _tipText.alignment = TextAnchor.UpperLeft;
            _tipText.supportRichText = true;
            _tipText.raycastTarget = false;
            _tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tipText.verticalOverflow = VerticalWrapMode.Overflow;
            var le = _tipText.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 300f;
            _tipGo.SetActive(false);
        }
    }
}
