using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using HarmonyLib;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Wardrobe
    {
        private static string Describe()
        {
            var race = S.Race;
            var klass = S.Klass;
            var sub = S.Sub;
            return (race != null ? race.Name : "?") + ", lvl " + S.Level + ", " + (klass != null ? klass.Name : "?")
                   + (sub != null ? " / " + sub.Name : "") + ", items " + S.Worn.Count + ", rating " + S.Rating;
        }

        internal static void Seed()
        {
            try { Blank(); }
            catch (Exception e) { Plugin.Caught("[wardrobe] own character not read: " + e.Message); }
            S.Settle(false);
        }

        private static bool Blank()
        {
            S.Forget();
            S.Undress();
            S.Sober();
            for (int i = 0; i < 7; i++) S.Dist[i] = 0;
            var info = Controllers.User?.UserInfo;
            if (info == null) return false;
            S.RaceId = (int)info.Race;
            S.Gender = (int)info.Gender;
            S.Level = info.Level;
            S.ClassId = (int)info.RpgClass;
            return true;
        }

        private static WardrobeThing Known(int slot, InventoryWearResponseMessageItem item, Dictionary<int, IGeneralThingInfoDescription> told, ref int adopted)
        {
            var thing = WardrobeData.Thing(item.ThingId);
            if (thing != null) return thing;
            IGeneralThingInfoDescription about = null;
            if (told != null) told.TryGetValue(item.ThingId, out about);
            if (about != null) thing = WardrobeData.Called(about.Name, about.Level ?? item.Level, item.Rarity);
            if (thing == null) thing = WardrobeData.Look(item.Image, item.Level, item.Rarity);
            if (thing == null && about != null && WardrobeData.Fits(slot, (int)about.ThingSubType))
            {
                thing = WardrobeData.Adopt(WardrobeData.FromGame(about));
                if (thing != null) adopted++;
            }
            return thing;
        }

        private static int Seed(Dictionary<int, InventoryWearResponseMessageItem> worn, Dictionary<int, IGeneralThingInfoDescription> told, int[] card, Dictionary<int, int> mastery)
        {
            int dressed = 0;
            int adopted = 0;
            try
            {
                if (Controllers.User?.UserInfo == null) { S.Settle(false); return 0; }
                Blank();
                if (mastery != null)
                {
                    S.Prefer.Clear();
                    for (int id = 0; id < S.Fit.Length; id++) S.Fit[id] = 0;
                    foreach (var pair in mastery) S.SetMastery(pair.Key, pair.Value);
                }
                S.Settle(false);
                var arts = new List<KeyValuePair<int, IGeneralThingInfoDescription>>();
                foreach (var pair in worn)
                {
                    var item = pair.Value;
                    if (item == null) continue;
                    if (item.Rarity == WardrobeArt.Rarity)
                    {
                        IGeneralThingInfoDescription about;
                        if (told != null && told.TryGetValue(item.ThingId, out about) && about != null && WardrobeData.Fits(pair.Key, (int)about.ThingSubType))
                            arts.Add(new KeyValuePair<int, IGeneralThingInfoDescription>(pair.Key, about));
                        continue;
                    }
                    var thing = Known(pair.Key, item, told, ref adopted);
                    if (thing == null || !WardrobeData.Fits(pair.Key, thing.Sub) || thing.Level > S.Level) continue;
                    S.Wear(pair.Key, thing);
                    dressed++;
                }
                foreach (var pair in WardrobeArt.FromGame(S, arts, card))
                {
                    if (pair.Value.Level > S.Level) continue;
                    InventoryWearResponseMessageItem real;
                    if (worn.TryGetValue(pair.Key, out real) && real != null && WardrobeArt.Look(real.Image)) pair.Value.Image = real.Image;
                    S.Wear(pair.Key, pair.Value);
                    dressed++;
                }
                foreach (var pair in new List<KeyValuePair<int, WardrobeThing>>(S.Worn)) S.Grant(pair.Value);
                if (adopted > 0) Notice.Show(Lang.F("Переодевалка: вещей нет в базе, взял из игры без требований: {0}", adopted), 5f);
                Plugin.Trace("[wardrobe] like mine: worn " + dressed + ", artifacts among them " + arts.Count + ", taken from the game " + adopted
                             + (card != null ? ", armor by zones from the card" : ", no card - artifact armor split evenly"));
            }
            catch (Exception e)
            {
                Plugin.Caught("[wardrobe] own character not read: " + e.Message);
                S.Settle(false);
            }
            return dressed;
        }

        internal static void Mine()
        {
            if (_seeding || Plugin.Instance == null) return;
            Plugin.Instance.StartCoroutine(MineRoutine());
        }

        private static IEnumerator MineRoutine()
        {
            _seeding = true;
            string key = _loadedKey;
            int edits = _edits;
            int me = 0;
            string login = null;
            float since = Time.unscaledTime;
            try
            {
                var info = Controllers.User?.UserInfo;
                if (info != null) { me = info.UserId; login = info.Login; }
                if (me > 0) Armor.AskNow(me, login);
            }
            catch (Exception e) { Plugin.Caught("[wardrobe] card: " + e.Message); }
            AskMastery();
            yield return Plugin.Instance.StartCoroutine(Artifacts.FetchWear());
            if (!Artifacts.WearArrived)
            {
                _seeding = false;
                if (_canvasGo != null) Notice.Show(Lang.T("Переодевалка: игра не ответила, что на тебе надето — манекен не тронут"), 5f);
                yield break;
            }
            var worn = new Dictionary<int, InventoryWearResponseMessageItem>(Storage.WornSlots());
            var told = new Dictionary<int, IGeneralThingInfoDescription>();
            int asked = Learn(worn, told);
            float t = 0f;
            while (t < 5f && told.Count < asked) { yield return null; t += Time.unscaledDeltaTime; }
            t = 0f;
            while (t < 3f && me > 0 && !Armor.HeardSince(me, since)) { yield return null; t += Time.unscaledDeltaTime; }
            t = 0f;
            while (t < 3f && _mastery == null) { yield return null; t += Time.unscaledDeltaTime; }
            var mastery = _mastery;
            _seeding = false;
            if (_canvasGo == null || _loadedKey != key) yield break;
            if (_edits != edits)
            {
                Notice.Show(Lang.T("Переодевалка: манекен поменяли, пока я читал персонажа, — «Как у меня» не применено"), 5f);
                yield break;
            }
            int[] card = null;
            if (me > 0 && Armor.HeardSince(me, since))
                card = new[]
                {
                    Armor.Zone(me, TargetBody.Head), Armor.Zone(me, TargetBody.Body), Armor.Zone(me, TargetBody.LeftHand),
                    Armor.Zone(me, TargetBody.RightHand), Armor.Zone(me, TargetBody.Legs)
                };
            int dressed = Seed(worn, told, card, mastery);
            Changed(true);
            if (mastery == null) Notice.Show(Lang.T("Переодевалка: игра не ответила, какие у тебя общие умения, — они не перенесены"), 5f);
            if (told.Count < asked) Notice.Show(Lang.F("Переодевалка: игра не рассказала про {0} {1}", asked - told.Count, Plural(asked - told.Count, Lang.T("вещь"), Lang.T("вещи"), Lang.T("вещей"))), 5f);
            else
            {
                int wanted = 0;
                foreach (var pair in worn) if (pair.Value != null && WardrobeData.IsSlot(pair.Key)) wanted++;
                if (dressed < wanted) Notice.Show(Lang.F("Переодевалка: надето {0} из {1}, остальных вещей нет в базе", dressed, wanted), 5f);
            }
        }

        private static void AskMastery()
        {
            _mastery = null;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return;
                if (!_masteryBound)
                {
                    nc.AddMessageListener(ResponseConsts.USER_MASTERY_RESPONCE, OnMastery);
                    _masteryBound = true;
                }
                nc.SendRequest(new UserMasteryRequest());
            }
            catch (Exception e) { Plugin.Caught("[wardrobe] skills request: " + e.Message); }
        }

        private static void OnMastery(object m)
        {
            try
            {
                var msg = m as Transport.Messages.Responses.User.UserAvailableMasteryResponseMessage;
                if (msg == null || !_seeding) return;
                var got = new Dictionary<int, int>();
                if (msg.Masteries != null)
                    foreach (var one in msg.Masteries)
                        if (one != null && one.SkillId > 0 && one.SkillLevel > 0) got[one.SkillId] = one.SkillLevel;
                _mastery = got;
                Plugin.Trace("[wardrobe] general skills of the character: " + got.Count);
            }
            catch (Exception e) { Plugin.Caught("[wardrobe] skills list: " + e.Message); }
        }

        private static int Learn(Dictionary<int, InventoryWearResponseMessageItem> worn, Dictionary<int, IGeneralThingInfoDescription> told)
        {
            int asked = 0;
            try
            {
                var cache = DependencyContainer.GetContainer()?.Resolve<GeneralThingInfoDescriptionManager>();
                if (cache == null) return 0;
                foreach (var pair in worn)
                {
                    var item = pair.Value;
                    if (item == null || item.ThingId <= 0 || !WardrobeData.IsSlot(pair.Key)) continue;
                    if (item.Rarity != WardrobeArt.Rarity && WardrobeData.Thing(item.ThingId) != null) continue;
                    int id = item.ThingId;
                    asked++;
                    cache.Get(id, got => { if (got != null) told[id] = got; });
                }
            }
            catch (Exception e) { Plugin.Caught("[wardrobe] artifact description: " + e.Message); }
            return asked;
        }

        internal static void Changed(bool keepSub)
        {
            _edits++;
            S.Settle(keepSub);
            Refresh();
            Paint();
            _dollDue = Time.unscaledTime + 0.12f;
            CloseMenu();
            WardrobePicker.Refresh();
            if (!WardrobePicker.IsOpen) WardrobeArt.Refresh();
            WardrobeCompare.Refresh();
            WardrobeElixirs.Refresh();
            WardrobeSkills.Refresh();
            Keep();
        }

        private static void Keep()
        {
            var active = WardrobeStore.Active;
            if (active == null || active.Key != _loadedKey) return;
            string body = S.Pack();
            if (body == active.Body) return;
            active.Body = body;
            WardrobeStore.Touch();
        }

        private static void Load(WardrobeManikin manikin)
        {
            CloseMenu();
            WardrobeArt.Close();
            int lost = S.Unpack(manikin.Body);
            _loadedKey = manikin.Key;
            WardrobeStore.ActiveKey = manikin.Key;
            if (manikin.Received && !manikin.Seen) manikin.Seen = true;
            WardrobeStore.Touch();
            if (S.Unknown.Count > 0)
            {
                Notice.Show(Lang.F("В манекене «{0}» нет в базе вещей: {1}. Они сохранены, ищу их в свежей базе", manikin.Title, S.Unknown.Count), 6f);
                WardrobeUpdate.Auto(true);
            }
            else if (lost > 0) Notice.Show(Lang.F("В манекене «{0}» не нашлось вещей: {1}", manikin.Title, lost), 5f);
        }

        private static void Switch(WardrobeManikin manikin)
        {
            if (manikin == null || manikin.Key == _loadedKey) return;
            Keep();
            WardrobePicker.Close();
            Load(manikin);
            Changed(true);
            Tabs();
            Named();
        }

        private static void NewOne()
        {
            if (WardrobeStore.OwnCount >= WardrobeStore.MaxOwn)
            {
                Notice.Show(Lang.F("Своих манекенов может быть не больше {0}. Удали ненужный.", WardrobeStore.MaxOwn), 5f);
                return;
            }
            Keep();
            Seed();
            var manikin = WardrobeStore.Add(WardrobeStore.FreeTitle(), S.Pack());
            if (manikin == null) return;
            WardrobePicker.Close();
            Load(manikin);
            Changed(true);
            Tabs();
            Named();
        }

        private static void CopyActive()
        {
            if (WardrobeStore.OwnCount >= WardrobeStore.MaxOwn)
            {
                Notice.Show(Lang.F("Своих манекенов может быть не больше {0}. Удали ненужный.", WardrobeStore.MaxOwn), 5f);
                return;
            }
            Keep();
            var active = WardrobeStore.Active;
            string title = Lang.F("{0} копия", active != null ? active.Title : Lang.T("Манекен"));
            var manikin = WardrobeStore.Add(title, S.Pack(), active);
            if (manikin == null) return;
            WardrobePicker.Close();
            Load(manikin);
            Changed(true);
            Tabs();
            Named();
            Notice.Show(Lang.F("Манекен скопирован в «{0}»", manikin.Title), 4f);
        }

        private static void DeleteActive()
        {
            var active = WardrobeStore.Active;
            if (active == null) return;
            Ask(Lang.F("Удалить манекен «{0}»{1}?", active.Title, active.Received ? Lang.F(" от {0}", active.From) : ""), () =>
            {
                WardrobeStore.Remove(active);
                WardrobeManikin next = null;
                foreach (var m in WardrobeStore.All) if (!m.Received) { next = m; break; }
                if (next == null && WardrobeStore.All.Count > 0) next = WardrobeStore.All[0];
                if (next == null)
                {
                    Seed();
                    next = WardrobeStore.Add(WardrobeStore.FreeTitle(), S.Pack());
                }
                _loadedKey = null;
                WardrobePicker.Close();
                Load(next);
                Changed(true);
                Tabs();
                Named();
            }, Lang.T("Удалить"));
        }

        private static void Rename(string text)
        {
            var active = WardrobeStore.Active;
            if (active == null) return;
            string title = WardrobeStore.Clean(text);
            if (title.Length == 0) { Named(); return; }
            if (title == active.Title) return;
            active.Title = title;
            WardrobeStore.Touch();
            Tabs();
        }

        private static void Named()
        {
            var active = WardrobeStore.Active;
            if (_nameInput != null && active != null) _nameInput.text = active.Title;
        }

        private static void Tabs()
        {
            if (_tabs == null) return;
            for (int i = _tabs.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_tabs.GetChild(i).gameObject);
            Blinks.Clear();
            int own = 0, got = 0;
            foreach (var m in WardrobeStore.All) if (m.Received) got++; else own++;
            if (_add != null) _add.gameObject.SetActive(own < WardrobeStore.MaxOwn);
            int count = own + got;
            float room = StripW - 8f - (got > 0 ? 96f : 0f);
            float wide = count > 0 ? Mathf.Clamp((room - 6f * (count - 1)) / count, 84f, 150f) : 150f;
            foreach (var m in WardrobeStore.All) if (!m.Received) Tab(m, wide);
            if (got == 0) return;
            var label = OnlineWindow.Label(_tabs, Lang.T("Прислали:"), 14, FontStyle.Bold, WardrobeLook.Faint);
            Size(label.gameObject, 90f);
            foreach (var m in WardrobeStore.All) if (m.Received) Tab(m, wide);
        }

        private static void Tab(WardrobeManikin manikin, float wide)
        {
            bool active = manikin.Key == _loadedKey;
            string text = manikin.Received ? manikin.Title + Lang.F("\n<size=11>от {0}</size>", manikin.From) : manikin.Title;
            var tab = Arrow(_tabs, text, () => Switch(manikin));
            Size(tab.gameObject, wide);
            tab.GetComponent<Image>().color = active ? WardrobeLook.Accent : manikin.Received ? WardrobeLook.TabReceived : WardrobeLook.Tab;
            var label = tab.GetComponentInChildren<Text>();
            if (label != null)
            {
                label.color = active ? WardrobeLook.OnAccent : manikin.Received ? WardrobeLook.ReceivedText : WardrobeLook.Label;
                label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
                label.fontSize = 14;
                label.supportRichText = true;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = 14;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
            }
            if (manikin.Received && !manikin.Seen)
            {
                var ring = tab.gameObject.AddComponent<Outline>();
                ring.effectDistance = new Vector2(3f, -3f);
                Blinks.Add(ring);
            }
        }

        private static void Size(GameObject go, float width)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = width;
            le.minHeight = le.preferredHeight = 40f;
        }

        internal static void Pick(int slot, WardrobeThing thing, bool all)
        {
            if (thing != null && slot == 11 && !WardrobeData.Fits(11, thing.Sub)) slot = 12;
            var group = all ? WardrobeData.Group(slot) : null;
            var slots = group ?? new[] { slot };
            if (thing == null)
            {
                foreach (int one in slots) S.Wear(one, null);
                WardrobePicker.Close();
                Changed(true);
                return;
            }
            if (S.Fits(thing))
            {
                Dress(slots, thing);
                return;
            }
            if (thing.Level > S.Level)
            {
                Notice.Show(Lang.F("«{0}» надевается с {1} уровня", Lang.Game(thing.Name), thing.Level), 5f);
                return;
            }
            var add = new int[7];
            int need = S.Missing(thing, add);
            if (need > S.Free)
            {
                Notice.Show(Lang.F("Не хватает статов на «{0}»: нужно ещё {1} ({2}), свободно {3}", Lang.Game(thing.Name), need, Gaps(add), S.Free), 7f);
                return;
            }
            Ask(Lang.F("Распределить {0} {1} ({2}), чтобы надеть «{3}»?", need, Plural(need, Lang.T("свободное очко"), Lang.T("свободных очка"), Lang.T("свободных очков")), Gaps(add)
                , Lang.Game(thing.Name)), () =>
            {
                if (!S.Grant(thing)) { Notice.Show(Lang.F("Не хватает статов на «{0}»", Lang.Game(thing.Name)), 5f); return; }
                Dress(slots, thing);
            });
        }

        private static void Dress(int[] slots, WardrobeThing thing)
        {
            foreach (int one in slots) S.Wear(one, thing);
            WardrobePicker.Close();
            Changed(true);
        }

        internal static void Reloaded()
        {
            foreach (int slot in new List<int>(S.Worn.Keys))
            {
                var old = S.Worn[slot];
                var same = WardrobeData.Same(old);
                if (same == null || !WardrobeData.Fits(slot, same.Sub)) S.Forget(slot, old);
                else S.Worn[slot] = same;
            }
            int back = S.Recall();
            if (back > 0 && _canvasGo != null) Notice.Show(Lang.F("Переодевалка: в базе нашлись вещи манекена: {0}", back), 5f);
            _statusSeen = null;
            if (_canvasGo != null) { Changed(true); return; }
            if (!_openWhenReady) return;
            _openWhenReady = false;
            if (WardrobeData.Ready()) Open();
            else Notice.Show(Lang.F("Переодевалка: {0}", WardrobeUpdate.Status), 8f);
        }

        private static void Status()
        {
            if (_stamp == null) return;
            string status = WardrobeUpdate.Status ?? "";
            string key = status + "|" + WardrobeUpdate.Busy + "|" + WardrobeData.Source + "|" + WardrobeData.Things.Count;
            if (key == _statusSeen) return;
            _statusSeen = key;
            _stamp.text = Lang.F("вещей {0}, {1} ({2}), рейтинг без заклинаний", WardrobeData.Things.Count, WardrobeData.Source, WardrobeData.Stamp);
            if (_updateNote != null) _updateNote.text = status;
            if (_update != null) _update.interactable = !WardrobeUpdate.Busy;
        }

        internal static string Gaps(int[] add)
        {
            var text = new StringBuilder();
            foreach (int i in WardrobeData.StatOrder)
            {
                if (add[i] <= 0) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append(Lang.T(WardrobeData.StatNames[i])).Append(" +").Append(add[i]);
            }
            return text.ToString();
        }

        internal static string Plural(int n, string one, string few, string many)
        {
            int mod100 = n % 100, mod10 = n % 10;
            if (mod100 >= 11 && mod100 <= 14) return many;
            if (mod10 == 1) return one;
            if (mod10 >= 2 && mod10 <= 4) return few;
            return many;
        }
    }
}
