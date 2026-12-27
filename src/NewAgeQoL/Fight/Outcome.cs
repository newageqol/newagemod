using System;
using System.Collections.Generic;
using Transport.Messages.Responses.Combat;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class Outcome
    {
        internal struct Shift
        {
            internal int Life;
            internal int Mana;
            internal int Stamina;
            internal int Expower;
        }

        private const int Indicators = 352;
        private const int RoundStart = 353;

        private static readonly Dictionary<int, Shift> Now = new Dictionary<int, Shift>();
        private static readonly HashSet<AnimationItem> SeenItems = new HashSet<AnimationItem>();
        private static readonly HashSet<AnimationGroup> SeenGroups = new HashSet<AnimationGroup>();
        private static readonly HashSet<AnimationItem> Absorbed = new HashSet<AnimationItem>();
        private static readonly HashSet<int> Assigned = new HashSet<int>();
        private static bool _looked;
        private static int _frame = -1;
        private static object _on;

        internal static Shift Of(ICombatData cd, int userId)
        {
            Collect(cd);
            Shift shift;
            return Now.TryGetValue(userId, out shift) ? shift : default(Shift);
        }

        internal static void Tick()
        {
            var nc = NetworkConnection.Instance;
            if (nc == null || !nc.IsConnected()) { _on = null; return; }
            if (ReferenceEquals(_on, nc)) return;
            nc.RemoveMessageListener(Indicators, OnIndicators);
            nc.AddMessageListener(Indicators, OnIndicators);
            nc.RemoveMessageListener(RoundStart, OnIndicators);
            nc.AddMessageListener(RoundStart, OnIndicators);
            _on = nc;
        }

        private static void OnIndicators(object m)
        {
            try
            {
                var msg = m as IndicatorsResponseMessage;
                if (msg == null || msg.Indicators == null) return;
                Assigned.Clear();
                foreach (var one in msg.Indicators)
                    if (one != null) Assigned.Add(one.UserId);
                int before = Absorbed.Count;
                Absorb(GameState.Combat());
                if (Absorbed.Count > before)
                    Journal.Trace("[outcome] server numbers came mid-calculation: " + (Absorbed.Count - before)
                        + " queued changes are already in them");
            }
            catch (Exception e) { Journal.Caught("[outcome] server numbers: " + e.Message); }
        }

        private static void Absorb(ICombatData cd)
        {
            if (cd == null || Assigned.Count == 0) return;
            Look();
            var processor = cd.AnimationProcessor;
            if (processor == null || processor.GroupCount == 0) return;
            _frame = -1;
            Collect(cd);
            foreach (var item in SeenItems)
            {
                var change = item as ChangeLifeAnimationItem;
                if (change != null && change.Target != null && Assigned.Contains(change.Target.UserId) && !change._startTime.HasValue)
                    Absorbed.Add(change);
            }
            _frame = -1;
        }

        private static void Collect(ICombatData cd)
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            Now.Clear();
            SeenItems.Clear();
            SeenGroups.Clear();
            if (cd == null) return;
            Look();
            try
            {
                var processor = cd.AnimationProcessor;
                if (processor == null || processor.GroupCount == 0) { Absorbed.Clear(); return; }
                Walk(processor.activeGroups);
                Walk(processor.groups);
            }
            catch (Exception e)
            {
                Now.Clear();
                Journal.Caught("[outcome] animation queue: " + e.Message);
            }
        }

        private static void Look()
        {
            if (_looked) return;
            _looked = true;
        }

        private static void Walk(List<AnimationGroup> groups)
        {
            if (groups == null) return;
            foreach (var group in groups) Walk(group);
        }

        private static void Walk(AnimationGroup group)
        {
            if (group == null || !SeenGroups.Add(group)) return;
            Walk(group.Items);
            Walk(group.wounds);
            Walk(group.blocks);
            Walk(group.GluedGroups);
        }

        private static void Walk(List<AnimationItem> items)
        {
            if (items == null) return;
            foreach (var item in items)
            {
                if (item == null || !SeenItems.Add(item)) continue;
                var change = item as ChangeLifeAnimationItem;
                if (change != null && change.Target != null && !change._startTime.HasValue && !Absorbed.Contains(change)) Add(change);
                Walk(item.Items);
            }
        }

        private static void Add(ChangeLifeAnimationItem change)
        {
            int id = change.Target.UserId;
            Shift shift;
            Now.TryGetValue(id, out shift);
            switch (change.AnimationName)
            {
                case AnimationItem.CHANGE_LIFE_ANIMATION: shift.Life += change.life; break;
                case AnimationItem.CHANGE_MANA_ANIMATION: shift.Mana += change.life; break;
                case AnimationItem.CHANGE_EXPOWER: shift.Expower += change.life; break;
                default: shift.Stamina += change.life; break;
            }
            Now[id] = shift;
        }
    }
}
