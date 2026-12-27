using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Transport.Messages.Responses.User.Professions;

namespace NewAgeQoL
{
    internal static class Trades
    {
        private static readonly Dictionary<int, double> Whole = new Dictionary<int, double>();
        private static readonly Dictionary<int, bool> Round = new Dictionary<int, bool>();

        internal static bool On
        {
            get { return Options.TradeTotal == null || Options.TradeTotal.Value; }
        }

        private static readonly Dictionary<int, int> Levels = new Dictionary<int, int>();
        private static float _askedAt = -999f;

        internal static bool CraftKnown => Levels.Count > 0;

        internal static int Craft
        {
            get
            {
                int best = 0, top = 0;
                foreach (var pair in Levels)
                    if (pair.Value > top) { top = pair.Value; best = pair.Key; }
                return best;
            }
        }

        private static readonly Dictionary<int, int> Points = new Dictionary<int, int>();

        internal static int Changes;

        internal static int PointsOf(int profession)
        {
            int points;
            return Points.TryGetValue(profession, out points) ? points : -1;
        }

        private static void Score(UserProfessionListResponseMessageItem item)
        {
            if (item.ProfessionId < 8 || item.ProfessionId > 10 || !item.CurrentValue.HasValue) return;
            int points = Math.Max(0, (int)Math.Floor(item.CurrentValue.Value + 1e-6));
            int had;
            if (Points.TryGetValue(item.ProfessionId, out had) && had == points) return;
            Points[item.ProfessionId] = points;
            Changes++;
        }

        internal static void Learn(UserProfessionListResponseMessage list)
        {
            if (list == null || list.Items == null) return;
            Levels.Clear();
            foreach (var item in list.Items)
            {
                if (item == null || item.ProfessionId < 8 || item.ProfessionId > 10) continue;
                Levels[item.ProfessionId] = Math.Max(0, item.CurrentLevel);
                Score(item);
            }
        }

        internal static void Forget()
        {
            Levels.Clear();
            Points.Clear();
            Whole.Clear();
            Round.Clear();
            _askedAt = -999f;
            Changes++;
        }

        internal static void AskCraft(bool fresh = false)
        {
            if ((CraftKnown && !fresh) || UnityEngine.Time.unscaledTime - _askedAt < (fresh ? 3f : 60f)) return;
            _askedAt = UnityEngine.Time.unscaledTime;
            try { NetworkConnection.Instance.SendRequest(new UserProfessionListRequest()); }
            catch (Exception e) { Journal.Caught("[professions] request: " + e.Message); }
        }

        internal static void Keep(UserProfessionListResponseMessageItem item, bool whole)
        {
            if (item == null) return;
            if (item.ProfessionId >= 8 && item.ProfessionId <= 10) Levels[item.ProfessionId] = Math.Max(0, item.CurrentLevel);
            Score(item);
            Whole[item.ProfessionId] = item.CurrentValue.GetValueOrDefault();
            Round[item.ProfessionId] = whole;
        }

        internal static string Total(int professionId)
        {
            double value;
            if (!Whole.TryGetValue(professionId, out value) || value <= 0d) return "";
            bool whole;
            if (!Round.TryGetValue(professionId, out whole)) whole = true;
            return value.ToString(whole ? "0" : "0.00", CultureInfo.CurrentCulture);
        }
    }

    [HarmonyPatch(typeof(ProfessionDescriptionData), nameof(ProfessionDescriptionData.Refresh))]
    internal static class TradeValuePatch
    {
        private static void Postfix(ProfessionDescriptionData __instance, UserProfessionListResponseMessageItem item)
        {
            try { Trades.Keep(item, __instance.IsIntValue); }
            catch (Exception e) { Journal.Caught("[professions] value: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(InventoryProfessionsIconWithDescriptionAndProgress), nameof(InventoryProfessionsIconWithDescriptionAndProgress.Initialize), new[] { typeof(IconWithDescriptionData) })]
    internal static class TradeRowPatch
    {
        private static void Postfix(InventoryProfessionsIconWithDescriptionAndProgress __instance, IconWithDescriptionData data)
        {
            try
            {
                if (!Trades.On || __instance == null) return;
                var mine = data as ProfessionDescriptionData;
                if (mine == null || !mine.ProfessionPresent) return;
                var label = __instance.LabelText;
                if (label == null) return;
                string total = Trades.Total(data.Id);
                if (total.Length == 0) return;
                label.supportRichText = true;
                label.text = data.Label + "  <color=#8a5a1e>" + total + "</color>";
            }
            catch (Exception e) { Journal.Caught("[professions] row: " + e.Message); }
        }
    }
}
