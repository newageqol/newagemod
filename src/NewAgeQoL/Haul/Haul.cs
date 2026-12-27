using System;
using System.Collections.Generic;
using Transport.Messages.Responses.Combat;
using UnityEngine;

namespace NewAgeQoL
{
    internal static partial class Haul
    {
        internal sealed class Thing
        {
            internal int Id;
            internal long Count;
            internal int Rarity;
            internal string Image;
        }

        internal sealed class Rival
        {
            internal string Name;
            internal int Level;
            internal int Won;
            internal int Lost;
        }

        internal sealed class Sum
        {
            internal int Fights;
            internal int Wins;
            internal long Exp;
            internal double Cash;
            internal long Kills;
            internal long Fell;
            internal int Slots;
            internal long Played;
            internal readonly Dictionary<int, Thing> Items = new Dictionary<int, Thing>();
            internal readonly Dictionary<string, long> Mobs = new Dictionary<string, long>();
            internal readonly Dictionary<string, Rival> Rivals = new Dictionary<string, Rival>();

            internal long Dropped
            {
                get
                {
                    long all = 0;
                    foreach (var one in Items.Values) all += one.Count;
                    return all;
                }
            }

            internal void Add(Sum other)
            {
                Fights += other.Fights;
                Wins += other.Wins;
                Exp += other.Exp;
                Cash += other.Cash;
                Kills += other.Kills;
                Fell += other.Fell;
                Slots += other.Slots;
                Played += other.Played;
                foreach (var one in other.Items.Values) Item(one.Id, one.Count, one.Rarity, one.Image);
                foreach (var pair in other.Mobs) Monster(pair.Key, pair.Value);
                foreach (var one in other.Rivals.Values) Face(one.Name, one.Level, one.Won, one.Lost);
            }

            internal void Item(int id, long count, int rarity, string image)
            {
                Thing one;
                if (!Items.TryGetValue(id, out one)) Items[id] = one = new Thing { Id = id };
                one.Count += count;
                if (rarity > 0) one.Rarity = rarity;
                if (!string.IsNullOrEmpty(image)) one.Image = image;
            }

            internal void Monster(string name, long count)
            {
                long had;
                Mobs.TryGetValue(name, out had);
                Mobs[name] = had + count;
            }

            internal void Face(string name, int level, int won, int lost)
            {
                Rival one;
                if (!Rivals.TryGetValue(name, out one)) Rivals[name] = one = new Rival { Name = name };
                if (level > 0) one.Level = level;
                one.Won += won;
                one.Lost += lost;
            }
        }

        internal static TimeSpan PlayedOf(Sum sum) => TimeSpan.FromTicks(sum.Played);

        internal sealed class Pair
        {
            internal readonly Sum Monster = new Sum();
            internal readonly Sum Pvp = new Sum();

            internal Sum Side(bool pvp) => pvp ? Pvp : Monster;
        }

        internal struct Duel
        {
            internal long At;
            internal bool Win;
        }

        private sealed class Foe
        {
            internal bool Player;
            internal string Name;
            internal int Level;
            internal bool Dead;
        }

        private const int ThingItem = 3;
        private const int SlotMinutes = 5;
        private const int KeepSlots = 8 * 24 * 60 / SlotMinutes;
        private const int KeepDuels = 60;
        private static readonly HashSet<int> Stones = new HashSet<int> { 170, 400, 401, 402, 403, 404, 405, 410, 411, 412, 413, 414, 415 };

        private static readonly SortedDictionary<long, Pair> Slots = new SortedDictionary<long, Pair>();
        private static readonly List<Duel> Duels = new List<Duel>();
        private static readonly Dictionary<int, Foe> Met = new Dictionary<int, Foe>();
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();
        private static readonly HashSet<int> Asked = new HashSet<int>();
        private static object _fight;
        private static float _lookAt;
        private static long _fightAt;
        private static readonly long LongestFight = TimeSpan.FromMinutes(30).Ticks;
        private static readonly long LongestPause = TimeSpan.FromMinutes(3).Ticks;

        internal static int Version { get; private set; }
        internal static long LastAt { get; private set; }
        internal static bool LastPvp { get; private set; }
        internal static string LastFoe { get; private set; }
        internal static readonly List<Thing> LastItems = new List<Thing>();

        internal static bool Shard(int id) => id >= 11481 && id <= 11495;

        internal static long SlotOf(long utcTicks) => utcTicks / TimeSpan.TicksPerMinute / SlotMinutes;

        internal static long SlotStart(long slot) => slot * SlotMinutes * TimeSpan.TicksPerMinute;

        internal static void Reset()
        {
            Slots.Clear();
            Duels.Clear();
            LastItems.Clear();
            LastAt = 0;
            Version++;
            Dirty();
            Journal.Trace("[haul] all stats reset");
        }

        private static void Clear(Sum sum)
        {
            sum.Fights = 0;
            sum.Wins = 0;
            sum.Exp = 0;
            sum.Cash = 0;
            sum.Kills = 0;
            sum.Fell = 0;
            sum.Slots = 0;
            sum.Played = 0;
            sum.Items.Clear();
            sum.Mobs.Clear();
            sum.Rivals.Clear();
        }

        internal static void Tick()
        {
            try
            {
                Load();
                Watch();
                Flush();
            }
            catch (Exception e) { Journal.Caught("[haul] " + e.Message); }
        }

        private static void Watch()
        {
            if (_owner == 0 || !GameState.InCombat() || Spectate.Peeking) return;
            if (Time.unscaledTime < _lookAt) return;
            _lookAt = Time.unscaledTime + 0.5f;
            Look();
        }

        private static void Look()
        {
            var cd = GameState.Combat();
            if (cd == null || cd.MyCharacter == null || cd.Characters == null) return;
            if (!ReferenceEquals(cd, _fight))
            {
                _fight = cd;
                _fightAt = DateTime.UtcNow.Ticks;
                Met.Clear();
            }
            var me = cd.MyCharacter;
            foreach (var pair in cd.Characters)
            {
                var one = pair.Value;
                if (one == null || one.UserId == me.UserId || one.Team == me.Team) continue;
                if (Stone(one.Race, one.Login)) continue;
                Foe foe;
                if (!Met.TryGetValue(one.UserId, out foe)) Met[one.UserId] = foe = new Foe();
                foe.Player = one is PlayerCharacter;
                if (!string.IsNullOrEmpty(one.Login)) foe.Name = one.Login.Trim();
                if (one.Level > 0) foe.Level = one.Level;
                bool dead = false;
                try { dead = one.Dead; }
                catch (Exception slip) { Journal.Slip("[haul]", slip); }
                if (dead) foe.Dead = true;
            }
        }

        private static bool Stone(int race, string login)
        {
            if (Stones.Contains(race)) return true;
            string name = (login ?? "").ToLowerInvariant();
            return name.Contains("монолит") || name.Contains("мемориал");
        }

        internal static void Fought(CombatResultResponseMessage message, CombatParticipantResultMessage me)
        {
            try
            {
                Load();
                if (_owner == 0 || message == null || me == null || Spectate.Peeking) return;
                try { Look(); }
                catch (Exception slip) { Journal.Slip("[haul]", slip); }
                bool win = me.Team == message.WinnerTeam;
                bool fell = false;
                try
                {
                    var cd = GameState.Combat();
                    if (cd != null && cd.MyCharacter != null) fell = cd.MyCharacter.Dead;
                }
                catch (Exception slip) { Journal.Slip("[haul]", slip); }
                bool pvp = false;
                foreach (var foe in Met.Values) if (foe.Player) { pvp = true; break; }
                var fight = new Sum();
                fight.Fights = 1;
                if (win) fight.Wins = 1;
                if (me.Exp > 0) fight.Exp = me.Exp;
                if (me.Cash > 0) fight.Cash = me.Cash;
                if (fell) fight.Fell = 1;
                string first = null;
                foreach (var foe in Met.Values)
                {
                    string name = string.IsNullOrEmpty(foe.Name) ? Lang.T("Без имени") : foe.Name;
                    if (foe.Player)
                    {
                        if (foe.Dead) fight.Kills++;
                        fight.Face(name, foe.Level, win ? 1 : 0, win ? 0 : 1);
                        if (first == null) first = name;
                        continue;
                    }
                    if (pvp || (!win && !foe.Dead)) continue;
                    fight.Kills++;
                    fight.Monster(name, 1);
                    if (first == null) first = name;
                }
                LastItems.Clear();
                if (message.Items != null)
                    foreach (var item in message.Items)
                    {
                        if (item == null || item.ItemType != ThingItem || item.Id <= 0 || Shard(item.Id)) continue;
                        long count = Math.Max(1L, (long)Math.Round(item.Value));
                        int rarity = item.Frame.HasValue ? item.Frame.Value : 0;
                        fight.Item(item.Id, count, rarity, item.Image);
                        LastItems.Add(new Thing { Id = item.Id, Count = count, Rarity = rarity, Image = item.Image });
                        Ask(item.Id);
                    }
                Met.Clear();
                _fight = null;
                long now = DateTime.UtcNow.Ticks;
                long began = _fightAt > 0 && _fightAt < now ? _fightAt : now;
                _fightAt = 0;
                fight.Played = Math.Min(now - began, LongestFight);
                long pause = began - LastAt;
                if (LastAt > 0 && pause > 0 && pause <= LongestPause) fight.Played += pause;
                LastAt = now;
                LastPvp = pvp;
                LastFoe = first;
                long slot = SlotOf(now);
                Pair bucket;
                if (!Slots.TryGetValue(slot, out bucket)) Slots[slot] = bucket = new Pair();
                fight.Slots = bucket.Side(pvp).Fights == 0 ? 1 : 0;
                bucket.Side(pvp).Add(fight);
                if (pvp)
                {
                    Duels.Add(new Duel { At = now, Win = win });
                    if (Duels.Count > KeepDuels) Duels.RemoveRange(0, Duels.Count - KeepDuels);
                }
                Trim(slot);
                Version++;
                Dirty();
                Journal.Trace("[haul] " + (pvp ? "pvp" : "monsters") + " fight " + (win ? "won" : "lost") + ", kills " + fight.Kills
                    + ", items " + fight.Dropped + ", exp " + fight.Exp);
            }
            catch (Exception e) { Journal.Caught("[haul] fight: " + e.Message); }
        }

        private static void Trim(long now)
        {
            long oldest = now - KeepSlots;
            var gone = new List<long>();
            foreach (var key in Slots.Keys)
            {
                if (key >= oldest) break;
                gone.Add(key);
            }
            foreach (var key in gone) Slots.Remove(key);
        }

        internal static Sum Total(int period, bool pvp)
        {
            long from = From(period);
            var all = new Sum();
            foreach (var pair in Slots)
            {
                if (SlotStart(pair.Key) < from) continue;
                var side = pair.Value.Side(pvp);
                if (side.Fights == 0) continue;
                all.Add(side);
            }
            return all;
        }

        internal static long From(int period)
        {
            var now = DateTime.UtcNow;
            switch (period)
            {
                case 0: return SlotStart(SlotOf(now.Ticks) - 11);
                case 1:
                    var kyiv = Kyiv.From(now);
                    return now.Ticks - (kyiv - kyiv.Date).Ticks;
            }
            return now.AddDays(-7).Ticks;
        }

        internal static List<Duel> DuelsOf(int period)
        {
            long from = From(period);
            var list = new List<Duel>();
            foreach (var one in Duels) if (one.At >= from) list.Add(one);
            return list;
        }

        internal static string NameOf(int id)
        {
            string name;
            if (Names.TryGetValue(id, out name) && !string.IsNullOrEmpty(name)) return name;
            try
            {
                var local = RecipeData.Thing(id);
                if (local != null && !string.IsNullOrEmpty(local.Name)) return Lang.Game(local.Name);
            }
            catch (Exception slip) { Journal.Slip("[haul]", slip); }
            Ask(id);
            return Lang.F("Предмет {0}", id);
        }

        private static void Ask(int id)
        {
            if (Names.ContainsKey(id) || !Asked.Add(id)) return;
            try
            {
                var cache = DependencyContainer.GetContainer()?.Resolve<GeneralThingInfoDescriptionManager>();
                if (cache == null) return;
                cache.Get(id, about =>
                {
                    try
                    {
                        if (about == null || string.IsNullOrEmpty(about.Name)) return;
                        Names[id] = about.Name;
                        Version++;
                        Dirty();
                    }
                    catch (Exception e) { Journal.Caught("[haul] name " + id + ": " + e.Message); }
                });
            }
            catch (Exception e) { Journal.Caught("[haul] name " + id + ": " + e.Message); }
        }
    }
}
