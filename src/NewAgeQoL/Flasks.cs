using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Thinginfo.Generalinfo;
using Transport.Messages.Responses.Things.Thingtabs;
using UnityEngine;

namespace NewAgeQoL
{
    internal static partial class Flasks
    {
        internal const int Rows = 4;

        private const int WinInventory = -104;
        private const int AllTab = 18;
        private const int BtnUse = 0x20;
        private const float CacheAge = 20f;
        private const float RescanEvery = 180f;
        private const float TickEvery = 0.2f;
        private const int FillLimit = 50;
        private const int NameLimit = 60;
        private const int Batch = 20;
        private const float Pause = 0.15f;

        private static readonly string[] Titles = { "Жизнь", "Мана", "Энергия", "Заряды" };

        private static readonly int[][] Kin =
        {
            new[] { 426, 427, 428, 2300, 2112, 2113, 2114, 2115, 2117, 2116 },
            new[] { 429, 430, 431, 2400, 2112, 2113, 2114, 2115, 2117, 2116 },
            new[] { 16501, 16502, 16503 },
            new[] { 16852, 16853, 16854, 16856, 16857, 16858 },
        };

        private struct Stack
        {
            internal int Inv, Tab, ThingId, Qty, SubType;
        }

        private static readonly List<Stack> Scanned = new List<Stack>();
        private static readonly HashSet<int> ScannedInv = new HashSet<int>();
        private static readonly HashSet<int> GotTabs = new HashSet<int>();
        private static readonly Dictionary<int, (bool Ok, string Err, int Left)> Ctx = new Dictionary<int, (bool, string, int)>();
        private static readonly Dictionary<int, string> Images = new Dictionary<int, string>();
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();
        private static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Sprite> Sharp = new Dictionary<string, Sprite>();
        private static readonly Dictionary<int, int[]> Facts = new Dictionary<int, int[]>();
        private static readonly Dictionary<int, int> Uses = new Dictionary<int, int>();
        private static readonly HashSet<int> AskedInfo = new HashSet<int>();
        private static readonly HashSet<string> Loading = new HashSet<string>();

        private static readonly int[] Left = { -1, -1, -1, -1 };
        private static readonly int[] Resolved = new int[Rows];
        private static readonly bool[] Checked = new bool[Rows];
        private static readonly int[] WatchedId = new int[Rows];
        private static readonly string[] WatchedWish = new string[Rows];
        private static readonly bool[] RowBusy = new bool[Rows];
        private static readonly float[] RowSince = new float[Rows];
        private static readonly int[] RowThing = new int[Rows];
        private static readonly string[] RowMsg = new string[Rows];

        private static string _scene = "";
        private static float _nextTick;
        private static List<int> _tabs;
        private static int _seen;
        private static bool _listeners, _scanBusy, _scanOk, _scanFull, _wasCombat, _urgent, _wanted;
        private static float _scanAt = -999f, _nextScan;
        private static float _busySince, _whyAt;

        internal static string Status = "";
        internal static float StatusAt;
        internal static int StatusRow = -1;


        internal static bool AnyBusy
        {
            get
            {
                for (int row = 0; row < Rows; row++) if (RowBusy[row]) return true;
                return false;
            }
        }

        private static ConfigEntry<int> Cfg(int row)
        {
            switch (row)
            {
                case 0: return Plugin.CfgFlaskHpId;
                case 1: return Plugin.CfgFlaskManaId;
                case 2: return Plugin.CfgFlaskEnergyId;
                case 3: return Plugin.CfgFlaskMushroomId;
            }
            return null;
        }

        internal static int Id(int row)
        {
            var cfg = row >= 0 && row < Rows ? Cfg(row) : null;
            return cfg != null ? cfg.Value : 0;
        }

        internal static ConfigEntry<int> IdEntry(int row) => row >= 0 && row < Rows ? Cfg(row) : null;

        internal static ConfigEntry<string> NameEntry(int row) => row >= 0 && row < Rows ? CfgName(row) : null;

        internal static string Title(int row) => row >= 0 && row < Titles.Length ? Lang.T(Titles[row]) : "";

        internal static bool Suits(int thingId, int row)
        {
            return thingId > 0 && row >= 0 && row < Kin.Length && System.Array.IndexOf(Kin[row], thingId) >= 0;
        }

        internal static int RowOf(ConfigEntry<int> entry)
        {
            if (entry == null) return -1;
            for (int row = 0; row < Rows; row++)
            {
                var mine = Cfg(row);
                if (mine == null) continue;
                if (ReferenceEquals(mine, entry)) return row;
                if (mine.Definition.Section == entry.Definition.Section && mine.Definition.Key == entry.Definition.Key) return row;
            }
            return -1;
        }

        private static ConfigEntry<string> CfgName(int row)
        {
            switch (row)
            {
                case 0: return Plugin.CfgFlaskHpName;
                case 1: return Plugin.CfgFlaskManaName;
                case 2: return Plugin.CfgFlaskEnergyName;
                case 3: return Plugin.CfgFlaskMushroomName;
            }
            return null;
        }

        private static string Wish(int row)
        {
            var cfg = row >= 0 && row < Rows ? CfgName(row) : null;
            return cfg != null ? (cfg.Value ?? "").Trim() : "";
        }

        internal static int Thing(int row)
        {
            if (row < 0 || row >= Rows) return 0;
            int id = Id(row);
            return id > 0 ? id : Resolved[row];
        }

        internal static bool Shown(int row) => Id(row) > 0 || Wish(row).Length > 0;

        internal static string Word(int row)
        {
            switch (row)
            {
                case 0: return Lang.T("ХП");
                case 1: return Lang.T("Мана");
                case 2: return Lang.T("Энка");
                case 3: return Lang.T("Заряды");
                default: return "";
            }
        }

        internal static bool Busy(int row) => row >= 0 && row < Rows && RowBusy[row];

        private static readonly int[] BadgeOf = { int.MinValue, int.MinValue, int.MinValue, int.MinValue };
        private static readonly string[] BadgeText = new string[Rows];

        internal static string Badge(int row)
        {
            if (!Shown(row)) return "";
            int left = Thing(row) <= 0 ? -1 : Left[row];
            if (BadgeOf[row] != left)
            {
                BadgeOf[row] = left;
                BadgeText[row] = left < 0 ? "?" : left.ToString();
            }
            return BadgeText[row];
        }

        internal static string Hint(int row)
        {
            if (!Shown(row)) return "";
            if (RowBusy[row]) return Lang.T(Titles[row]) + ": " + (RowMsg[row] ?? "…");

            int id = Thing(row);
            if (id <= 0) return Lang.F("{0}: «{1}» в сумке не найдено", Lang.T(Titles[row]), Wish(row));

            string name = NameOf(id);
            string head = !string.IsNullOrEmpty(name) ? name : Lang.T(Titles[row]);
            bool wantFill = true;
            return head + " — " + (wantFill ? Lang.T("до полного") : Lang.T("не до полного")) + Hotkeys.Tail("flask:" + row);
        }

        internal static Sprite Icon(int row) => IconFor(Thing(row));

        internal static Sprite IconFor(int id)
        {
            var exact = Exact(id);
            return exact != null ? exact : Fallback();
        }

        internal static Sprite Exact(int id)
        {
            if (id <= 0) return null;

            string image;
            lock (Images) image = Images.TryGetValue(id, out var img) ? img : null;
            if (string.IsNullOrEmpty(image)) { AskInfo(id); return null; }

            if (Sharp.TryGetValue(image, out var crisp))
            {
                if (crisp != null && crisp.texture != null) return crisp;
                Sharp.Remove(image);
                Loading.Remove(image);
            }
            LoadRemote(image);
            if (Icons.TryGetValue(image, out var known))
            {
                if (known != null && known.texture != null) return known;
                Icons.Remove(image);
            }
            try
            {
                var s = AtlasUtils.GetThingSprite(image);
                if (s != null && s.name != "unknown") { Icons[image] = s; return s; }
            }
            catch (System.Exception slip) { Plugin.Slip("[Flasks]", slip); }
            return null;
        }

        internal static string ImageOf(int thingId)
        {
            lock (Images) return Images.TryGetValue(thingId, out var img) && !string.IsNullOrEmpty(img) ? img : null;
        }

        internal static int RarityOf(int thingId)
        {
            lock (Facts) return Facts.TryGetValue(thingId, out var f) ? f[1] : 0;
        }

        internal static int LevelOf(int thingId)
        {
            lock (Facts) return Facts.TryGetValue(thingId, out var f) ? f[2] : 0;
        }

        internal static bool CanWear(int thingId)
        {
            int mask;
            lock (Uses) return Uses.TryGetValue(thingId, out mask) && mask == 0;
        }

        internal static bool UseOf(int thingId, out int mask)
        {
            lock (Uses) return Uses.TryGetValue(thingId, out mask);
        }

        internal static void RecallUse(int thingId, int mask)
        {
            if (thingId <= 0) return;
            lock (Uses) if (!Uses.ContainsKey(thingId)) Uses[thingId] = mask;
        }

        internal static void NoteUse(int thingId, int canUse)
        {
            if (thingId <= 0) return;
            lock (Uses) Uses[thingId] = canUse;
        }

        internal static void Note(int thingId, string image, int subType, int rarity, int level)
        {
            if (thingId <= 0) return;
            if (!string.IsNullOrEmpty(image)) lock (Images) Images[thingId] = image;
            lock (Facts)
            {
                if (!Facts.TryGetValue(thingId, out var f) || f == null) f = new int[4];
                if (subType > 0) f[0] = subType;
                if (rarity > 0) f[1] = rarity;
                if (level > 0) f[2] = level;
                Facts[thingId] = f;
            }
        }

        internal static void AskName(int thingId)
        {
            if (thingId <= 0 || NameOf(thingId) != null) return;
            AskInfo(thingId);
        }

        internal static List<int> BagThings()
        {
            var seen = new HashSet<int>();
            var list = new List<int>();
            lock (Scanned)
                foreach (var one in Scanned)
                    if (one.Qty > 0 && seen.Add(one.ThingId))
                        list.Add(one.ThingId);
            return list;
        }

        internal static bool Scanning => _scanBusy;

        internal static bool HasBag => Fresh;

        internal static bool Refilling => (_refillAt > 0f && !_recheck) || _refilling;

        internal static float ScannedAt => _scanAt;

        internal static bool Picking;

        private static bool Fresh
        {
            get { lock (Scanned) return Scanned.Count > 0; }
        }

        internal static string State()
        {
            int stacks;
            lock (Scanned) stacks = Scanned.Count;
            return "scan running " + _scanBusy + ", row busy " + AnyBusy
                 + ", until scan " + Mathf.Max(0f, _nextScan - RealTime.Now).ToString("0.0")
                 + " s, stacks in memory " + stacks;
        }

        internal static int Consumables(List<int> ids, Dictionary<int, int> subtypes, Dictionary<int, int> quantities)
        {
            if (ids == null || subtypes == null || quantities == null) return 0;
            ids.Clear();
            subtypes.Clear();
            quantities.Clear();
            int left = 0;
            lock (Scanned)
                for (int i = 0; i < Scanned.Count; i++)
                {
                    var s = Scanned[i];
                    if (!Consumable(s.SubType) || s.Qty <= 0) continue;
                    int had;
                    if (quantities.TryGetValue(s.ThingId, out had)) { quantities[s.ThingId] = had + s.Qty; continue; }
                    ids.Add(s.ThingId);
                    quantities[s.ThingId] = s.Qty;
                    subtypes[s.ThingId] = s.SubType;
                    if (NameOf(s.ThingId) == null) left++;
                }
            return left;
        }

        internal static int SubTypeOf(int thingId)
        {
            lock (Scanned) foreach (var s in Scanned) if (s.ThingId == thingId) return s.SubType;
            lock (Facts) if (Facts.TryGetValue(thingId, out var f) && f[0] > 0) return f[0];
            return 0;
        }

        internal static bool Known(int thingId)
        {
            lock (Facts) return Facts.ContainsKey(thingId);
        }

        internal static int QtyOf(int thingId)
        {
            int q = 0;
            lock (Scanned) foreach (var s in Scanned) if (s.ThingId == thingId) q += s.Qty;
            return q;
        }

        internal static int InvOf(int thingId)
        {
            lock (Scanned) foreach (var s in Scanned) if (s.ThingId == thingId && s.Qty > 0) return s.Inv;
            return 0;
        }

        internal static int QtyOf(int thingId, HashSet<int> skipInv)
        {
            int q = 0;
            lock (Scanned)
                foreach (var s in Scanned)
                    if (s.ThingId == thingId && (skipInv == null || !skipInv.Contains(s.Inv))) q += s.Qty;
            return q;
        }

        internal static string DisplayName(int thingId)
        {
            string n = NameOf(thingId);
            return string.IsNullOrEmpty(n) ? null : n;
        }

        internal static void RequestScan()
        {
            _wanted = true;
            _nextScan = 0f;
        }

        internal static void RequestScanNow()
        {
            _urgent = true;
            _nextScan = 0f;
        }

        internal static void RetryNames(int cap)
        {
            var ids = new List<int>();
            var seen = new HashSet<int>();
            lock (Scanned)
                foreach (var s in Scanned)
                    if (Consumable(s.SubType) && s.Qty > 0 && seen.Add(s.ThingId) && NameOf(s.ThingId) == null)
                        ids.Add(s.ThingId);
            if (ids.Count > cap) ids.RemoveRange(cap, ids.Count - cap);
            lock (AskedInfo) foreach (int id in ids) AskedInfo.Remove(id);
            foreach (int id in ids) AskInfo(id);
        }

        internal static void RequestNames()
        {
            List<int> ids;
            lock (Scanned)
            {
                ids = new List<int>();
                foreach (var s in Scanned)
                    if (Consumable(s.SubType) && s.Qty > 0 && NameOf(s.ThingId) == null)
                        ids.Add(s.ThingId);
            }
            foreach (int id in ids) AskInfo(id);
        }

        private static Sprite Fallback()
        {
            try { return AtlasUtils.GetThingTabImage(EThingTabType.NON_COMBAT_USED_TAB); }
            catch { return null; }
        }

        private static void LoadRemote(string image)
        {
            if (string.IsNullOrEmpty(image) || !Loading.Add(image)) return;
            try
            {
                RemoteImageLoader.Instance.Load(
                    "https://files.nura.biz/site/images/things100x100/" + image + ".png",
                    sprite => { if (sprite != null) Sharp[image] = sprite; },
                    error => Plugin.Trace("[flasks] image '" + image + "' failed to load: " + error));
            }
            catch (System.Exception slip) { Plugin.Slip("[Flasks]", slip); }
        }

        private static void AskInfo(int thingId)
        {
            if (thingId <= 0) return;
            lock (AskedInfo) if (AskedInfo.Contains(thingId)) return;
            if (!EnsureListeners()) return;
            if (!Send(new GeneralThingHintRequest(thingId))) return;
            lock (AskedInfo) AskedInfo.Add(thingId);
        }

        private static void Learn(int thingId, string image, string name)
        {
            if (thingId <= 0) return;
            if (!string.IsNullOrEmpty(image)) lock (Images) Images[thingId] = image;
            if (!string.IsNullOrEmpty(name)) lock (Names) Names[thingId] = name;
        }

        private static string NameOf(int thingId)
        {
            lock (Names) return Names.TryGetValue(thingId, out var n) && !string.IsNullOrEmpty(n) ? n : null;
        }

        private static bool Consumable(int subType) => subType == 16 || subType == 18 || subType == 54;

        private static void ResolveWishes()
        {
            for (int row = 0; row < Rows; row++)
            {
                Checked[row] = _scanOk;
                int id = Id(row);
                if (id > 0) { Resolved[row] = id; continue; }
                string want = Wish(row);
                Resolved[row] = want.Length > 0 ? Kinned(row) : 0;
                if (Resolved[row] > 0) Settle(row, want);
            }
        }

        private static int Kinned(int row)
        {
            if (row < 0 || row >= Kin.Length) return 0;
            lock (Scanned)
                foreach (int kin in Kin[row])
                    foreach (var s in Scanned)
                        if (s.ThingId == kin && s.Qty > 0) return kin;
            return 0;
        }

        private static void Settle(int row, string want)
        {
            var cfg = Cfg(row);
            var name = CfgName(row);
            int id = Resolved[row];
            if (cfg == null || name == null || id <= 0) return;
            try
            {
                cfg.Value = id;
                name.Value = "";
                WatchedId[row] = id;
                WatchedWish[row] = "";
                Plugin.Trace("[flasks] " + Titles[row] + ": '" + want + "' now stored as id " + id);
            }
            catch (System.Exception e) { Plugin.Caught("[flasks] name to id conversion: " + e.Message); }
        }

        private static bool NeedNames()
        {
            for (int row = 0; row < Rows; row++)
                if (Id(row) <= 0 && Wish(row).Length > 0) return true;
            return false;
        }

        private static IEnumerator NameConsumables()
        {
            if (!NeedNames()) yield break;

            var need = new List<int>();
            lock (Scanned)
                foreach (var s in Scanned)
                    if (Consumable(s.SubType) && NameOf(s.ThingId) == null && !need.Contains(s.ThingId))
                        need.Add(s.ThingId);
            if (need.Count == 0) yield break;
            if (!EnsureListeners()) yield break;

            int asked = 0;
            foreach (int id in need)
            {
                if (asked++ >= NameLimit) break;
                if (!Send(new GeneralThingHintRequest(id))) yield break;
                yield return Wait(0.06f);
            }
            yield return Wait(0.4f);
        }

        internal static void DropIcons()
        {
            Icons.Clear();
            Loading.Clear();
        }

        private static float _purse = -1f;
        private static float _purseAt;
        private static float _waited;
        private static float _chestAgain;

        private const float RefillDelay = 2.5f;
        private static float _refillAt;
        private const float RefillWatch = 7f;
        private const float RefillAgain = 0.5f;
        private static float _refillUntil;
        private static bool _recheck;
        private static bool _resultIn;
        private static bool _freshIn;
        private static readonly bool[] RefillDone = new bool[Rows];

        private static bool _refilling;

        private static object _boundTo;

        private const float Answer = 6f;
        private const float Quick = 1f;

        private static readonly Dictionary<int, int> Awaited = new Dictionary<int, int>();
    }

    [HarmonyLib.HarmonyPatch(typeof(CombatController), "OnCombatResultResponse")]
    internal static class FlasksResultPatch
    {
        private static void Postfix() => Flasks.FightResult();
    }

    [HarmonyLib.HarmonyPatch(typeof(SessionController), "OnUpdateUserIndicatorsResponse")]
    internal static class FlasksNumbersPatch
    {
        private static void Postfix() => Flasks.Numbers();
    }
}
