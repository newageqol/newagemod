using System;
using System.Collections.Generic;
using System.Text;
using Transport.Messages.Responses.Combat.States;
using UnityEngine;

namespace NewAgeQoL
{
    internal sealed partial class SkillList
    {
        private const int Sure = 95;
        private const int FearAura = 67;
        private const int Suppression = 97;
        private const int PureMind = 3;
        private const int SpellBlessing = 188;
        private const int FocusAura = 165;
        private const int CoalitionHymn = 218;

        internal static int Pull(int type, int id)
        {
            if (type == 6 && id == FearAura || type == 3 && id == Suppression) return -1;
            if (type == 4 && id == PureMind || type == 6 && id == FocusAura || type == 1 && (id == SpellBlessing || id == CoalitionHymn)) return 1;
            return 0;
        }

        private static int Might(UserEnchantmentsResponseItem it)
        {
            int sum = 0;
            if (it.Sources != null) foreach (var source in it.Sources) sum += source.Power;
            return sum;
        }

        internal static int Sway(List<UserEnchantmentsResponseItem> items)
        {
            int sum = 0;
            if (items == null) return sum;
            foreach (var it in items)
                if (it != null) sum += Pull(it.StateType, it.StateId) * Math.Max(1, Might(it));
            return sum;
        }

        internal static bool Doubtful(int chance) => chance < Sure;

        private static List<UserEnchantmentsResponseItem> OnMe()
        {
            var cd = GameState.Combat();
            var me = cd != null ? cd.MyCharacter : null;
            return me != null && FighterHint.Effects(me.UserId, out var items) ? items : null;
        }

        internal static bool Cast(int id, out int chance, out int sway)
        {
            chance = 0;
            sway = 0;
            if (!GameState.InCombat() || Spectate.Peeking) return false;
            var book = Spells.Book();
            var spell = book != null ? book.GetButton(id) : null;
            if (spell == null) return false;
            chance = spell.Probability;
            sway = Sway(OnMe());
            return true;
        }

        private static void Odds(Cell cell, IQuickButton skill, int sway, bool bright)
        {
            var label = cell.Count;
            if (label == null) return;
            var spell = skill as Spell;
            bool show = spell != null && Doubtful(spell.Probability);
            if (label.enabled != show) label.enabled = show;
            if (!show) return;
            if (cell.Chance != spell.Probability)
            {
                cell.Chance = spell.Probability;
                label.fontSize = 11;
                label.text = Num(spell.Probability) + "%";
            }
            var tint = sway < 0 ? Theme.Bad : sway > 0 ? Theme.Good : Theme.Body;
            tint.a = bright ? 1f : 0.6f;
            if (label.color != tint) label.color = tint;
        }

        private string Luck(IQuickButton skill)
        {
            var spell = _spells ? skill as Spell : null;
            if (spell == null) return "";
            var items = OnMe();
            int sway = Sway(items);
            var text = new StringBuilder("<color=").Append(sway < 0 ? "#f07a6e" : sway > 0 ? "#7ed68a" : "#d6dae0").Append('>')
                .Append(Lang.F("шанс каста {0}%", spell.Probability)).Append("</color>");
            if (items == null) return text.ToString();
            foreach (var it in items)
            {
                int pull = it != null ? Pull(it.StateType, it.StateId) : 0;
                if (pull == 0) continue;
                int power = Might(it);
                text.Append("\n<color=").Append(pull < 0 ? "#f07a6e" : "#7ed68a").Append('>').Append(FighterHint.StateName(it));
                if (power > 0) text.Append(pull < 0 ? " −" : " +").Append(power).Append('%');
                text.Append("</color>");
            }
            return text.ToString();
        }
    }
}
