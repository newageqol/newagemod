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
        private static void Listen()
        {
            var nc = NetworkConnection.Instance;
            if (nc == null || !nc.IsConnected()) { _on = null; return; }
            if (ReferenceEquals(_on, nc)) return;
            nc.RemoveMessageListener(ResponseConsts.USER_ENCHANTMENT_RESPONCE, OnStates);
            nc.AddMessageListener(ResponseConsts.USER_ENCHANTMENT_RESPONCE, OnStates);
            nc.RemoveMessageListener(ResponseConsts.STATE_GROUPS_ON_USER_RESPONSE, OnGroups);
            nc.AddMessageListener(ResponseConsts.STATE_GROUPS_ON_USER_RESPONSE, OnGroups);
            nc.RemoveMessageListener(ResponseConsts.COMBAT_USERS_WITH_CHANGING_STATES_RESPONSE, OnChanging);
            nc.AddMessageListener(ResponseConsts.COMBAT_USERS_WITH_CHANGING_STATES_RESPONSE, OnChanging);
            nc.RemoveMessageListener(ResponseConsts.NEW_ROUND_RESPONCE, OnRound);
            nc.AddMessageListener(ResponseConsts.NEW_ROUND_RESPONCE, OnRound);
            nc.RemoveMessageListener(ResponseConsts.UNITY3D_USER_INFO_RESPONSE, OnWho);
            nc.AddMessageListener(ResponseConsts.UNITY3D_USER_INFO_RESPONSE, OnWho);
            nc.RemoveMessageListener(ResponseConsts.WEAR_RESPONCE, OnSwap);
            nc.AddMessageListener(ResponseConsts.WEAR_RESPONCE, OnSwap);
            nc.RemoveMessageListener(ResponseConsts.ANIMATION_RESPONCE, Drinks.OnAnimation);
            nc.AddMessageListener(ResponseConsts.ANIMATION_RESPONCE, Drinks.OnAnimation);
            nc.RemoveMessageListener(ResponseConsts.QUICK_SLOTS_RESPONSE, Drinks.OnButtons);
            nc.AddMessageListener(ResponseConsts.QUICK_SLOTS_RESPONSE, Drinks.OnButtons);
            nc.RemoveMessageListener(ResponseConsts.USE_BUTTON_RESPONCE, Drinks.OnUsed);
            nc.AddMessageListener(ResponseConsts.USE_BUTTON_RESPONCE, Drinks.OnUsed);
            _on = nc;
        }

        private static void OnStates(object m)
        {
            var msg = m as UserEnchantmentsResponseMessage;
            if (msg == null) return;
            var fresh = msg.Items != null ? new List<UserEnchantmentsResponseItem>(msg.Items) : new List<UserEnchantmentsResponseItem>();
            List<UserEnchantmentsResponseItem> was;
            bool same = States.TryGetValue(msg.UserId, out was) && was != null && was.Count == fresh.Count;
            States[msg.UserId] = fresh;
            Branches.Saw(fresh);
            Prediction.Saw(msg.UserId, fresh);
            FirstAsk.Remove(msg.UserId);
            if (!same) Journal.Seldom("[fighter] states " + msg.UserId + ": " + fresh.Count);
        }

        private static void Forget()
        {
            States.Clear();
            Rough.Clear();
            AskedNames.Clear();
            AskedAt.Clear();
            FirstAsk.Clear();
            NudgedAt.Clear();
            Swept.Clear();
            RankAsk.Clear();
            _sweepAt = 0f;
            _rowsSig = "";
            Drinks.Forget();
        }

        private static void Sweep(ICombatData cd)
        {
            if (cd == null || cd.Characters == null) return;
            if (Time.unscaledTime < _sweepAt) return;
            _sweepAt = Time.unscaledTime + 1f;
            int myId = cd.MyCharacter != null ? cd.MyCharacter.UserId : 0;
            bool foes = false;
            foreach (var kv in cd.Characters)
            {
                var one = kv.Value;
                if (one == null || one.UserId <= 0 || one.UserId == myId) continue;
                if (cd.MyCharacter != null && one.Team == cd.MyCharacter.Team) continue;
                foes = true;
                break;
            }
            int fresh = 0;
            foreach (var kv in cd.Characters)
            {
                if (kv.Value == null || kv.Key == 0) continue;
                if (foes && kv.Key != myId) Branches.Want(kv.Key, kv.Value.Login);
                if (!Swept.Add(kv.Key)) continue;
                Ask(kv.Key);
                fresh++;
            }
            if (fresh > 0) Journal.Seldom("[fighter] requested states for " + fresh + " fighters");
        }

        private static void OnRound(object m)
        {
            Drinks.OnRound(m);
            Drinks.Learn();
            Swept.Clear();
            _sweepAt = 0f;
        }

        private static void OnChanging(object m)
        {
            var msg = m as ListIntMessage;
            if (msg == null || msg.Value == null) return;
            foreach (int id in msg.Value) Nudge(id);
        }

        private static void Nudge(int userId)
        {
            if (userId == 0) return;
            float at;
            if (NudgedAt.TryGetValue(userId, out at) && Time.unscaledTime - at < 0.8f) return;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return;
                NudgedAt[userId] = Time.unscaledTime;
                nc.SendRequest(new GetStateGroupsOnUserRequest(userId));
                nc.SendRequest(new UserEnchantmentsRequest(userId));
            }
            catch (Exception e) { Journal.Caught("[fighter] nudge " + userId + ": " + e.Message); }
        }

        private static void OnGroups(object m)
        {
            var msg = m as StateGroupsOnUserResponseMessage;
            if (msg == null) return;
            var list = new List<UserEnchantmentsResponseItem>();
            if (msg.Groups != null)
                foreach (var g in msg.Groups)
                    if (g != null)
                        list.Add(new UserEnchantmentsResponseItem(g.StateId, g.StateType, g.Highlighting, 0));
            List<UserEnchantmentsResponseItem> had;
            bool same = Rough.TryGetValue(msg.UserId, out had) && had != null && had.Count == list.Count;
            Rough[msg.UserId] = list;
            FirstAsk.Remove(msg.UserId);
            if (!same && (!States.TryGetValue(msg.UserId, out var exact) || exact == null || exact.Count != list.Count))
                Journal.Seldom("[fighter] state groups " + msg.UserId + ": " + list.Count);
        }

        private static void OnSwap(object m)
        {
            var wear = m as WearResponseMessage;
            if (wear == null || wear.UserId <= 0 || wear.ExchangeWeapon != true || !GameState.InCombat()) return;
            RankAsk[wear.UserId] = Time.unscaledTime + RankDelay;
        }

        private static void AskRanks()
        {
            if (RankAsk.Count == 0) return;
            List<int> due = null;
            foreach (var pair in RankAsk)
                if (Time.unscaledTime >= pair.Value) (due ?? (due = new List<int>())).Add(pair.Key);
            if (due == null) return;
            var nc = NetworkConnection.Instance;
            foreach (int userId in due)
            {
                RankAsk.Remove(userId);
                try
                {
                    if (nc != null && nc.IsConnected()) nc.SendRequest(new UserInfoRequest(userId, null));
                }
                catch (Exception e) { Journal.Caught("[fighter] rank " + userId + ": " + e.Message); }
            }
        }

        private static void Rerank(Unity3DUserInfoResponseMessage info)
        {
            if (info.Rank <= 0 || !GameState.InCombat()) return;
            var cd = GameState.Combat();
            var ch = cd != null ? cd.GetCharacter(info.UserId) : null;
            if (ch == null || ch.IsBot || ch.Rank == info.Rank) return;
            Journal.Trace("[fighter] rank " + info.UserId + ": " + ch.Rank + " -> " + info.Rank);
            ch.Rank = info.Rank;
        }

        private static void OnWho(object m)
        {
            var info = m as Unity3DUserInfoResponseMessage;
            if (info == null || info.UserId <= 0) return;
            try { Rerank(info); } catch (Exception e) { Journal.Caught("[fighter] rank: " + e.Message); }
            if (string.IsNullOrEmpty(info.Login)) return;
            string had;
            if (Names.TryGetValue(info.UserId, out had) && had == info.Login) return;
            Names[info.UserId] = info.Login;
            NamesVersion++;
        }

        private static string NameOf(int userId)
        {
            if (userId <= 0) return "";
            string name;
            if (Names.TryGetValue(userId, out name) && !string.IsNullOrEmpty(name)) return name;
            AskName(userId);
            return "#" + userId;
        }

        private static void AskName(int userId)
        {
            if (userId <= 0 || AskedNames.Contains(userId)) return;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return;
                nc.SendRequest(new UserInfoRequest(userId, null));
                AskedNames.Add(userId);
            }
            catch (Exception e) { Journal.Caught("[fighter] name " + userId + ": " + e.Message); }
        }

        internal static bool Silent(int userId)
        {
            float at;
            return FirstAsk.TryGetValue(userId, out at) && Time.unscaledTime - at > 1.5f;
        }

        internal static void Ask(int userId)
        {
            if (userId == 0) return;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return;
                AskedAt[userId] = Time.unscaledTime;
                if (!FirstAsk.ContainsKey(userId)) FirstAsk[userId] = Time.unscaledTime;
                nc.SendRequest(new UserEnchantmentsRequest(userId));
                NudgedAt[userId] = Time.unscaledTime;
                nc.SendRequest(new GetStateGroupsOnUserRequest(userId));
            }
            catch (Exception e) { Journal.Caught("[fighter] state request: " + e.Message); }
        }
    }
}
