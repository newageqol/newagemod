using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Hotkeys
    {
        private static void AskMasteries()
        {
            if (Chars.Who == 0 || SideButtons.InCombat() || !SideButtons.InWorld()) return;
            if (_askedFor != Chars.Who)
            {
                _askedFor = Chars.Who;
                _heard = 0;
                _tries = 0;
            }
            if (_heard == HeardAll || _tries >= 3) return;
            if (Time.unscaledTime < _askAt) return;
            _askAt = Time.unscaledTime + 10f;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return;
                if (!_boundMastery)
                {
                    nc.AddMessageListener(ResponseConsts.USER_MASTERY_RESPONCE, OnMasteries);
                    nc.AddMessageListener(ResponseConsts.USER_SPELLBOOK_DODGES_LIST_RESPONSE, OnDodges);
                    _boundMastery = true;
                }
                _tries++;
                if ((_heard & 1) == 0) nc.SendRequest(new UserMasteryRequest());
                if ((_heard & 2) == 0) nc.SendRequest(new UserSpellbookDodgesListRequest(Dodges));
                for (int i = 0; i < Schools.Length; i++)
                    if ((_heard & (4 << i)) == 0) nc.SendRequest(new UserSpellbookDodgesListRequest(Schools[i]));
                Plugin.Trace("[hotkeys] asked the game for skills, dodges and spells of character " + Chars.Who + ", attempt " + _tries);
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] skills request: " + e.Message); }
        }

        internal static void Recheck()
        {
            _heard = 0;
            _tries = 0;
            _askAt = 0f;
            Plugin.Trace("[hotkeys] magic shop closed, asking the game for spells again");
        }

        private static void OnMasteries(object m)
        {
            try
            {
                var msg = m as Transport.Messages.Responses.User.UserAvailableMasteryResponseMessage;
                if (msg == null) return;
                _heard |= 1;
                Known();
                int added = 0, saw = 0, passive = 0, noName = 0, dropped = 0;
                var have = new HashSet<int>();
                if (msg.ClassMasteries != null)
                    foreach (var one in msg.ClassMasteries)
                    {
                        if (one == null || one.SkillLevel <= 0) continue;
                        saw++;
                        int id = one.SkillId;
                        if (id <= 0) continue;
                        have.Add(id);
                        if (!Active(id)) { passive++; continue; }
                        string name = Named(id);
                        if (name == null) { noName++; continue; }
                        string key = "skill:" + id;
                        string was;
                        if (Learned.TryGetValue(key, out was) && was == name) continue;
                        Learned[key] = name;
                        added++;
                        Revive(key);
                    }
                foreach (string key in new List<string>(Learned.Keys))
                {
                    if (!key.StartsWith("skill:", StringComparison.Ordinal)) continue;
                    int id;
                    if (!int.TryParse(key.Substring(6), out id) || have.Contains(id) || !Classy(id)) continue;
                    Learned.Remove(key);
                    dropped++;
                }
                Plugin.Seldom("[hotkeys] character class skills " + saw + ": stored " + added
                             + ", no longer learned " + dropped + ", passive skipped " + passive + ", unnamed " + noName
                             + "; general skills skipped, they are passive");
                if (added > 0 || dropped > 0) KeepKnown();
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] skills list: " + e.Message); }
        }

        private static void OnDodges(object m)
        {
            try
            {
                var msg = m as Transport.Messages.Responses.User.UserSpellbookDodgesListResponseMessage;
                if (msg == null || msg.Items == null) return;
                bool dodges = msg.Selector == Dodges;
                int school = Array.IndexOf(Schools, msg.Selector);
                if (!dodges && school < 0) return;
                _heard |= dodges ? 2 : 4 << school;
                Known();
                int added = 0, noName = 0;
                var unnamed = new StringBuilder();
                foreach (var item in msg.Items)
                {
                    if (item == null) continue;
                    int id = dodges ? item.Value3 : item.Value1;
                    if (id <= 0) continue;
                    string name = dodges ? Dodged(id) : Cast(id);
                    if (name == null) { noName++; unnamed.Append(' ').Append(id); continue; }
                    string key = (dodges ? "trick:" : "spell:") + id;
                    string was;
                    if (Learned.TryGetValue(key, out was) && was == name) continue;
                    Learned[key] = name;
                    added++;
                    Revive(key);
                }
                Plugin.Trace("[hotkeys] " + (dodges ? "dodges" : "spells of school " + msg.Selector) + " of the character " + msg.Items.Count
                             + ": stored " + added + ", unnamed " + noName + (noName > 0 ? " (id" + unnamed + ")" : ""));
                if (added > 0) KeepKnown();
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] dodges and spells list: " + e.Message); }
        }

        private static string Cast(int id)
        {
            try
            {
                string text = ResourceStrings.GetString("spells.spell" + id + ".name");
                if (string.IsNullOrEmpty(text) || text.StartsWith("spells.", StringComparison.Ordinal)) return null;
                return SkillList.Spoken(text);
            }
            catch { return null; }
        }

        private static string Dodged(int id)
        {
            try
            {
                string key = "dodges.dodge" + id + ".name";
                string text = ResourceStrings.GetString(key);
                if (string.IsNullOrEmpty(text) || text.StartsWith("dodges.", StringComparison.Ordinal)) return null;
                return SkillList.Spoken(text);
            }
            catch { return null; }
        }

        private static string Pursuit()
        {
            try
            {
                string key = "combat.gui.combatbutton.hanting_on.name";
                string text = ResourceStrings.GetString(key);
                if (string.IsNullOrEmpty(text) || text == key) return null;
                return SkillList.Spoken(text);
            }
            catch { return null; }
        }

        private static bool Active(int id)
        {
            try
            {
                var db = ClassSkillsDatabase.Instance;
                var row = db != null ? db.GetData(id) : null;
                return row == null || row.Active;
            }
            catch { return true; }
        }

        private static bool Classy(int id)
        {
            try
            {
                var db = ClassSkillsDatabase.Instance;
                return db != null && db.GetData(id) != null;
            }
            catch { return false; }
        }

        private static string Named(int id)
        {
            try
            {
                string text = ResourceStrings.GetSkillName(id);
                if (string.IsNullOrEmpty(text) || text.StartsWith("abilities.", StringComparison.Ordinal)) return null;
                return SkillList.Spoken(text);
            }
            catch { return null; }
        }

        private static void Learn()
        {
            if (Time.unscaledTime < _learnAt) return;
            _learnAt = Time.unscaledTime + 3f;
            if (!SideButtons.InCombat()) return;
            Known();
            bool fresh = false;
            var counted = new List<string>();
            foreach (var kind in new[] { SkillList.Kind.Abilities, SkillList.Kind.Tricks, SkillList.Kind.Spells })
            {
                var seenNow = SkillList.Of(kind);
                counted.Add(Mark(kind) + " " + seenNow.Count);
                foreach (var one in seenNow)
                {
                    if (one == null || string.IsNullOrEmpty(one.Name)) continue;
                    if (one.Id == DodgesButtonStateHolder.HantingOffButtonId) continue;
                    string key = Mark(kind) + ":" + one.Id;
                    string name = SkillList.Spoken(one.Name);
                    if (Learned.TryGetValue(key, out var was) && was == name) continue;
                    Learned[key] = name;
                    fresh = true;
                    Revive(key);
                }
            }
            string seen = string.Join(", ", counted.ToArray());
            if (fresh || seen != _seenButtons) Plugin.Seldom("[hotkeys] buttons visible in combat: " + seen);
            _seenButtons = seen;
            if (fresh) KeepKnown();
        }

        private static string Mark(SkillList.Kind kind)
        {
            return kind == SkillList.Kind.Tricks ? "trick" : kind == SkillList.Kind.Spells ? "spell" : "skill";
        }

        private static void Known()
        {
            if (_knownRead) return;
            _knownRead = true;
            Learned.Clear();
            string saved = Plugin.CfgHotkeySkills != null ? Plugin.CfgHotkeySkills.Value : "";
            if (string.IsNullOrEmpty(saved)) return;
            foreach (string part in saved.Split(PairSplit))
            {
                if (string.IsNullOrEmpty(part)) continue;
                int at = part.IndexOf(NameSplit);
                if (at <= 0) continue;
                string key = part.Substring(0, at);
                if (key.EndsWith(":" + DodgesButtonStateHolder.HantingOffButtonId, StringComparison.Ordinal)) continue;
                Learned[key] = part.Substring(at + 1);
            }
        }

        private static void KeepKnown()
        {
            if (Plugin.CfgHotkeySkills == null) return;
            var text = new StringBuilder();
            foreach (var pair in Learned)
            {
                if (text.Length > 0) text.Append(PairSplit);
                text.Append(pair.Key).Append(NameSplit).Append(pair.Value);
            }
            Plugin.CfgHotkeySkills.Value = text.ToString();
            _parsed = false;
            Plugin.Trace("[hotkeys] skills and dodges remembered: " + Learned.Count);
        }

        private static List<Act> Fixed()
        {
            return new List<Act>
            {
                new Act { Key = "win:inventory", Group = "Окна", Title = Lang.T("Инвентарь"), Fallback = "I",
                    Do = () => Spells.Menu(UserMenuController.ETabs.Inventory) },
                new Act { Key = "win:spells", Group = "Окна", Title = Lang.T("Книга магии"), Do = Spells.Open },
                new Act { Key = "win:daily", Group = "Окна", Title = Lang.T("Задания дня"),
                    Do = () => DependencyContainer.GetContainer()?.Resolve<DailyTasksWindowController>()?.OpenByButton() },
                new Act { Key = "win:quests", Group = "Окна", Title = Lang.T("Задания списком"), Do = QuestWindow.Toggle },
                new Act { Key = "win:online", Group = "Окна", Title = Lang.T("Кто в игре"), Fallback = "F9", Do = OnlineWindow.Toggle },

                new Act { Key = "world:town", Group = "Мир", Title = Lang.T("Вернуться в город"), Do = SideButtons.GoHome },

                new Act { Key = "fight:phase", Group = "Бой", Title = Lang.T("Завершить фазу"), Fallback = "Tab", Do = Phase },
                new Act { Key = "fight:strike", Group = "Бой", Title = Lang.T("Удар"), Fallback = "Space", Do = Strike.Key },
                new Act { Key = "fight:next", Group = "Бой", Title = Lang.T("Следующий враг"), Do = Targets.Next },
                new Act { Key = "fight:nextally", Group = "Бой", Title = Lang.T("Следующий союзник"), Do = Targets.NextAlly },
                new Act { Key = WalkKeys.GoKey, Group = "Бой", Title = Lang.T("Шаг на клетку, выбранную стрелками"), Fallback = "Return", Do = WalkKeys.Go },

                new Act { Key = "flask:0", Group = "Банки", Title = Lang.T("Банка жизни"), Do = () => Flasks.Use(0) },
                new Act { Key = "flask:1", Group = "Банки", Title = Lang.T("Банка маны"), Do = () => Flasks.Use(1) },
                new Act { Key = "flask:2", Group = "Банки", Title = Lang.T("Банка энергии"), Do = () => Flasks.Use(2) },
                new Act { Key = "flask:3", Group = "Банки", Title = Lang.T("Заряды"), Do = () => Flasks.Use(3) },
            };
        }

        private static void Phase()
        {
            try
            {
                var ctrl = Controllers.Get<CombatButtonsController>();
                if (ctrl == null) return;
                var button = HarmonyLib.AccessTools.Property(typeof(CombatButtonsController), "EndPhaseButton")
                    ?.GetValue(ctrl, null) as EndPhaseButton;
                if (button == null) { Plugin.Trace("[hotkeys] no phase button"); return; }
                button.OnClick();
            }
            catch (Exception e) { Plugin.Caught("[hotkeys] phase: " + e.Message); }
        }

        internal static List<Act> All()
        {
            var list = Fixed();
            Known();
            var live = new Dictionary<string, string>();
            if (SideButtons.InCombat())
                foreach (var kind in new[] { SkillList.Kind.Abilities, SkillList.Kind.Tricks, SkillList.Kind.Spells })
                    foreach (var one in SkillList.Of(kind))
                        if (one != null && !string.IsNullOrEmpty(one.Name) && one.Id != DodgesButtonStateHolder.HantingOffButtonId)
                            live[Mark(kind) + ":" + one.Id] = SkillList.Spoken(one.Name);

            foreach (var pair in Learned)
                if (!live.ContainsKey(pair.Key)) live[pair.Key] = SkillList.Spoken(pair.Value);
            string chase = "trick:" + DodgesButtonStateHolder.HantingOnButtonId;
            if (!live.ContainsKey(chase))
            {
                string title = Pursuit();
                if (title != null) live[chase] = title;
            }

            foreach (var pair in live)
            {
                int at = pair.Key.IndexOf(':');
                if (at <= 0) continue;
                string kind = pair.Key.Substring(0, at);
                int id;
                if (!int.TryParse(pair.Key.Substring(at + 1), out id)) continue;
                string group = kind == "trick" ? "Приёмы" : kind == "spell" ? "Магия" : "Умения";
                list.Add(new Act
                {
                    Key = pair.Key,
                    Group = group,
                    Title = pair.Value,
                    Do = () => SkillList.Use(kind, id),
                });
            }
            var place = new Dictionary<Act, int>();
            for (int i = 0; i < list.Count; i++) place[list[i]] = i;
            list.Sort((a, b) =>
            {
                int byGroup = Order(a.Group).CompareTo(Order(b.Group));
                if (byGroup != 0) return byGroup;
                if (Order(a.Group) < 4) return place[a].CompareTo(place[b]);
                return string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
            });
            return list;
        }

        private static int Order(string group)
        {
            switch (group)
            {
                case "Окна": return 0;
                case "Мир": return 1;
                case "Бой": return 2;
                case "Банки": return 3;
                case "Умения": return 4;
                case "Приёмы": return 5;
                default: return 6;
            }
        }
    }

    internal sealed class SpellShopWatch : MonoBehaviour
    {
        private void OnDisable() => Hotkeys.Recheck();
    }

    [HarmonyLib.HarmonyPatch(typeof(MagicShopController), "BuildWindow")]
    internal static class SpellShopWatchPatch
    {
        private static void Postfix(BasePanelContentWindow __result)
        {
            try { if (__result != null && __result.GetComponent<SpellShopWatch>() == null) __result.gameObject.AddComponent<SpellShopWatch>(); }
            catch (Exception e) { Plugin.Caught("[hotkeys] magic shop watch: " + e.Message); }
        }
    }
}
