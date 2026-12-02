using System;
using System.Text;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.User.Friends;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class OnlineWindow
    {
        private static void Rebuild()
        {
            if (_rows == null) return;
            var players = Everyone;
            OnlineList.CopyTo(players);
            players.Sort(ByLevel);
            OnlineList.AskClanCodes(players);

            string drawn = Drawn(players);
            if (drawn == _drawn)
            {
                Carry();
                Dress();
                if (_rowsFade != null) _rowsFade.alpha = OnlineList.Busy && !_friends && OnlineList.Age < 0 ? 0.4f : 1f;
                Say(StatusText(Shown.Count));
                return;
            }
            _drawn = drawn;

            for (int i = _rows.childCount - 1; i >= 0; i--)
            {
                var old = _rows.GetChild(i).gameObject;
                old.SetActive(false);
                UnityEngine.Object.Destroy(old);
            }
            Pending.Clear();
            Dressing.Clear();
            OnlineCharms.Clear();

            var shown = Shown;
            shown.Clear();
            var stack = _rows.GetComponent<VerticalLayoutGroup>();
            if (_mode != null) _mode.gameObject.SetActive(!_friends);
            if (_friends)
            {
                if (stack != null) stack.spacing = 14f;
                int mates = Mates(shown);
                if (_title != null) _title.text = Lang.T("Друзья") + (mates > 0 ? ": " + mates : "");
            }
            else
            {
                foreach (var p in players)
                    if (_query.Length == 0 || Key(p).IndexOf(_query, StringComparison.Ordinal) >= 0) shown.Add(p);
                if (stack != null) stack.spacing = _byClan ? 14f : 3f;
                if (_byClan) ByClans(shown);
                else foreach (var p in shown) Line(p, _rows);
                if (_title != null) _title.text = Lang.T("Кто в игре") + (players.Count > 0 ? ": " + players.Count : "");
            }

            bool busy = OnlineList.Busy;
            if (_rowsFade != null) _rowsFade.alpha = busy && !_friends && OnlineList.Age < 0 ? 0.4f : 1f;
            Say(StatusText(shown.Count));
            if (_scroll != null && !_keepScroll) _scroll.verticalNormalizedPosition = 1f;
        }

        private static string Drawn(List<OnlinePlayer> players)
        {
            var sb = DrawnText;
            sb.Length = 0;
            sb.Append(_friends ? 'f' : 'o').Append(_byClan ? 'c' : 'l').Append('\u001f').Append(_query).Append('\u001f');
            foreach (var p in players) Put(sb, p);
            if (_friends)
                foreach (var f in Friends.List)
                    sb.Append('\u001e').Append(f.UserId).Append(',').Append(f.Login).Append(',').Append(f.Level)
                      .Append(',').Append(f.PromptId.HasValue ? f.PromptId.Value.ToString() : "-");
            return sb.ToString();
        }

        private static void Put(StringBuilder sb, OnlinePlayer p)
        {
            string sprite;
            int code;
            sb.Append('\u001e').Append(p.Id).Append(',').Append(p.Login).Append(',').Append(p.Level).Append(',').Append(p.Class)
              .Append(',').Append(p.Clan).Append(',').Append(p.Rank).Append(',').Append(p.Rights)
              .Append(p.Vip ? 'v' : '-').Append(p.Admin ? 'a' : '-').Append(p.Dealer ? 'd' : '-').Append(p.Away ? 'z' : '-');
            if (OnlineList.ClanSprite(p.Clan, out sprite)) sb.Append(',').Append(sprite);
            if (OnlineList.ClanCode(p.Clan, out code)) sb.Append(',').Append(code);
            if (_byClan && !string.IsNullOrEmpty(p.Clan)) sb.Append(',').Append(OnlineList.ClanName(p.Clan));
        }

        private static void Carry()
        {
            foreach (var row in Dressing)
            {
                if (row.Player == null) continue;
                var now = OnlineList.ById(row.Player.Id);
                if (now != null) row.Player = now;
            }
        }

        private static int ByLevel(OnlinePlayer a, OnlinePlayer b)
        {
            int c = b.Level.CompareTo(a.Level);
            return c != 0 ? c : string.Compare(a.Login, b.Login, StringComparison.OrdinalIgnoreCase);
        }

        private static void Line(OnlinePlayer p, Transform host)
        {
            try { AddRow(p, host); }
            catch (Exception e) { Plugin.Caught("[online] row " + p.Login + ": " + e.Message); }
        }

        private static void ByClans(List<OnlinePlayer> list)
        {
            var order = new List<string>();
            var groups = new Dictionary<string, List<OnlinePlayer>>();
            foreach (var p in list)
            {
                string key = p.Clan ?? "";
                List<OnlinePlayer> one;
                if (!groups.TryGetValue(key, out one)) { one = new List<OnlinePlayer>(); groups[key] = one; order.Add(key); }
                one.Add(p);
            }
            order.Sort((a, b) =>
            {
                if (a.Length == 0 || b.Length == 0) return a.Length == b.Length ? 0 : (a.Length == 0 ? 1 : -1);
                int c = groups[b].Count.CompareTo(groups[a].Count);
                return c != 0 ? c : string.Compare(ClanTitle(a), ClanTitle(b), StringComparison.OrdinalIgnoreCase);
            });
            foreach (var key in order)
            {
                var one = groups[key];
                one.Sort(ByLevel);
                var host = AddGroup(ClanTitle(key), one.Count, key.Length == 0);
                foreach (var p in one) Line(p, host);
            }
        }

        private static int Mates(List<OnlinePlayer> shown)
        {
            var asks = new List<KeyValuePair<FriendMessage, OnlinePlayer>>();
            var live = new List<KeyValuePair<FriendMessage, OnlinePlayer>>();
            var gone = new List<KeyValuePair<FriendMessage, OnlinePlayer>>();
            int mates = 0;
            foreach (var f in Friends.List)
            {
                if (!f.PromptId.HasValue) mates++;
                var online = OnlineList.ById(f.UserId);
                var p = online ?? new OnlinePlayer { Id = f.UserId, Login = f.Login ?? "", Level = f.Level };
                if (_query.Length > 0 && Key(p).IndexOf(_query, StringComparison.Ordinal) < 0) continue;
                var pair = new KeyValuePair<FriendMessage, OnlinePlayer>(f, p);
                if (f.PromptId.HasValue) asks.Add(pair);
                else if (online != null) live.Add(pair);
                else gone.Add(pair);
                shown.Add(p);
            }
            MateGroup(asks, Lang.T("Запросы в друзья"), false);
            MateGroup(live, Lang.T("В игре"), false);
            MateGroup(gone, Lang.T("Не в игре"), true);
            return mates;
        }

        private static void MateGroup(List<KeyValuePair<FriendMessage, OnlinePlayer>> list, string name, bool loose)
        {
            if (list.Count == 0) return;
            list.Sort((a, b) => ByLevel(a.Value, b.Value));
            var host = AddGroup(name, list.Count, loose);
            foreach (var pair in list)
            {
                bool online = OnlineList.ById(pair.Key.UserId) != null;
                try { AddRow(pair.Value, host, pair.Key, online); }
                catch (Exception e) { Plugin.Caught("[online] friend row " + pair.Value.Login + ": " + e.Message); }
            }
        }

        private static string ClanTitle(string icon)
        {
            if (string.IsNullOrEmpty(icon)) return Lang.T("Без клана");
            string name = OnlineList.ClanName(icon);
            return name.Length > 0 ? name : icon;
        }

        private static Transform AddGroup(string name, int count, bool loose)
        {
            Color tone = loose ? WardrobeLook.Label : WardrobeLook.Accent;
            var go = new GameObject("QoLClan", typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(_rows, false);
            Stack(go.GetComponent<VerticalLayoutGroup>(), new RectOffset(0, 0, 0, 0), 6f);

            var headGo = new GameObject("head", typeof(RectTransform), typeof(LayoutElement));
            headGo.transform.SetParent(go.transform, false);
            var le = headGo.GetComponent<LayoutElement>();
            le.preferredHeight = 30f; le.minHeight = 30f; le.flexibleWidth = 1f;

            var t = Label(headGo.transform, name, 17, FontStyle.Bold, tone);
            t.alignment = TextAnchor.MiddleLeft;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(4f, 2f), new Vector2(-56f, 0f));

            var n = Label(headGo.transform, count.ToString(), 15, FontStyle.Bold, WardrobeLook.Faint);
            n.alignment = TextAnchor.MiddleRight;
            n.raycastTarget = false;
            n.horizontalOverflow = HorizontalWrapMode.Overflow;
            Place(n.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-52f, 2f), new Vector2(-6f, 0f));

            var lineGo = new GameObject("line", typeof(RectTransform), typeof(Image));
            lineGo.transform.SetParent(headGo.transform, false);
            Place((RectTransform)lineGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(2f, 0f), new Vector2(-2f, 1f));
            var line = lineGo.GetComponent<Image>();
            line.color = new Color(tone.r, tone.g, tone.b, 0.35f);
            line.raycastTarget = false;

            var bodyGo = new GameObject("rows", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGo.transform.SetParent(go.transform, false);
            Stack(bodyGo.GetComponent<VerticalLayoutGroup>(), new RectOffset(16, 0, 0, 0), 3f);

            var railGo = new GameObject("rail", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            railGo.transform.SetParent(bodyGo.transform, false);
            railGo.GetComponent<LayoutElement>().ignoreLayout = true;
            Place((RectTransform)railGo.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 2f), new Vector2(7f, -2f));
            var rail = railGo.GetComponent<Image>();
            rail.color = new Color(tone.r, tone.g, tone.b, 0.35f);
            rail.raycastTarget = false;
            return bodyGo.transform;
        }

        private static void Stack(VerticalLayoutGroup vlg, RectOffset padding, float spacing)
        {
            vlg.padding = padding;
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
        }

        private static void PaintMode()
        {
            if (_modeText != null)
                _modeText.text = _byClan
                    ? Lang.T("Кланы: <color=#e2b85c>вкл</color>")
                    : Lang.T("Кланы: <color=#747b85>выкл</color>");
            if (_friendsText != null)
                _friendsText.text = _friends
                    ? Lang.T("Друзья: <color=#e2b85c>вкл</color>")
                    : Lang.T("Друзья: <color=#747b85>выкл</color>");
        }

        private static void SwitchFriends()
        {
            _friends = !_friends;
            if (_friends) Friends.Ask();
            PaintMode();
            Rebuild();
        }

        private static void SwitchMode()
        {
            _byClan = !_byClan;
            if (Plugin.CfgOnlineByClan != null) Plugin.CfgOnlineByClan.Value = _byClan;
            PaintMode();
            Rebuild();
        }

        private static void AddRow(OnlinePlayer p, Transform host, FriendMessage friend = null, bool online = true)
        {
            var go = UnityEngine.Object.Instantiate(_rowPrefab, host, false);
            Clones.StripHotkeys(go, _rowPrefab);
            go.name = "QoLRow";
            go.SetActive(true);
            var rt = (RectTransform)go.transform;
            float h = rt.rect.height > 4f ? rt.rect.height : (rt.sizeDelta.y > 4f ? rt.sizeDelta.y : 34f);
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.preferredHeight = h; le.minHeight = h; le.flexibleWidth = 1f;

            var w = go.GetComponent<UserRowWidget>();
            if (w == null) throw new Exception("no UserRowWidget in prefab");
            var msg = Row(p);
            bool drawn = !msg.ClanIconCode.HasValue || ClanArt(msg.ClanIconCode.Value) != null;
            w.Data = msg;
            Flatten(w, p.Away || !online);
            MarkAway(w, p.Away || !online);
            if (online)
            {
                OnlineCharms.Decorate(w, p, (RectTransform)_panelGo.transform);
                Dressing.Add(new Dressed { Widget = w, Player = p, Shape = OnlineCharms.Shape(p) });
            }
            var resolver = friend != null ? Friends.Menu() ?? _resolver : _resolver;
            object menu = friend != null ? (object)new UserContextMenuData(friend.UserId, friend.Login) { PromptId = friend.PromptId } : null;
            w.OnItemClickDelegate = item => { try { ChatDock.WriteTo(p.Id, p.Login); } catch (Exception e) { Plugin.Caught("[online] click: " + e.Message); } };
            w.OnRightButtonClickDelegate = item =>
            {
                try { ContextMenu.ShowContextMenu(go, resolver, menu ?? item.Data, EContextMenuSide.Left); }
                catch (Exception e) { Plugin.Caught("[online] menu: " + e.Message); }
            };
            if (!drawn) Pending.Add(new KeyValuePair<UserRowWidget, OnlinePlayer>(w, p));
        }

        internal static Sprite ClanArt(int code)
        {
            try
            {
                var s = ClanIconCodeMaker.GetIcon(code);
                if (s != null && s.texture == null)
                {
                    var made = AccessTools.Field(typeof(ClanIconCodeMaker), "GeneratedIcons")?.GetValue(null) as Dictionary<int, Sprite>;
                    if (made != null && made.Remove(code)) s = ClanIconCodeMaker.GetIcon(code);
                }
                return Quickslots.Faded(s) ? null : s;
            }
            catch { return null; }
        }

        private static void RetryIcons()
        {
            if (Pending.Count == 0) return;
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                var w = Pending[i].Key;
                var p = Pending[i].Value;
                if (w == null) { Pending.RemoveAt(i); continue; }
                int code;
                if (!OnlineList.ClanCode(p.Clan, out code)) { Pending.RemoveAt(i); continue; }
                if (ClanArt(code) == null) continue;
                try { w.Data = Row(p); Flatten(w, p.Away); MarkAway(w, p.Away); } catch { }
                Pending.RemoveAt(i);
            }
        }

        internal static void MakeCloseButton(Transform host, Action onClose)
        {
            GameObject go = null;
            try
            {
                var proto = VisualPrefabsHolder.Instance.SummonPlayerDialog?.GetComponent<SummonPlayerDialog>()?.CloseButton;
                if (proto != null)
                {
                    go = UnityEngine.Object.Instantiate(proto.gameObject, host, false);
                    Clones.StripHotkeys(go, proto.gameObject);
                    go.name = "QoLClose";
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(14f, 14f);
                    rt.localScale = Vector3.one * 0.8f;
                    var b = go.GetComponent<Button>();
                    b.onClick.RemoveAllListeners();
                    b.onClick.AddListener(() => onClose());
                    go.SetActive(true);
                }
            }
            catch (Exception e) { Plugin.Caught("[online] game close button failed: " + e.Message); if (go != null) UnityEngine.Object.Destroy(go); go = null; }
            if (go != null) return;

            var closeGo = new GameObject("close", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(host, false);
            var crt = (RectTransform)closeGo.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(1f, 1f);
            crt.sizeDelta = new Vector2(34f, 34f); crt.anchoredPosition = new Vector2(-8f, -8f);
            closeGo.GetComponent<Image>().color = WardrobeLook.Danger;
            closeGo.GetComponent<Button>().onClick.AddListener(() => onClose());
            var x = Label(closeGo.transform, "X", 20, FontStyle.Bold, Color.white);
            Place(x.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        internal static Button MakeGameButton(Transform host, string text, float width, float height, Action onClick)
        {
            var go = new GameObject("QoLRefresh", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(host, false);
            var image = go.GetComponent<Image>();
            image.sprite = Rounded(8);
            image.type = Image.Type.Sliced;
            image.color = WardrobeLook.Button;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width; le.preferredHeight = height; le.minHeight = height;

            var t = Label(go.transform, text, 15, FontStyle.Bold, WardrobeLook.Bright);
            float padX = Mathf.Min(14f, width * 0.1f);
            float padY = Mathf.Min(6f, height * 0.14f);
            Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(padX, padY), new Vector2(-padX, -padY));
            t.alignment = TextAnchor.MiddleCenter;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 10;
            t.resizeTextMaxSize = 15;

            var b = go.GetComponent<Button>();
            b.targetGraphic = image;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            b.colors = colors;
            b.onClick.AddListener(() => onClick());
            return b;
        }

        internal static void Flatten(UserRowWidget widget, bool away)
        {
            try
            {
                var back = widget.GetComponent<Image>();
                if (back != null)
                {
                    back.sprite = Rounded(8);
                    back.type = Image.Type.Sliced;
                    back.color = WardrobeLook.Tab;
                }
                var pick = AccessTools.Field(typeof(UserRowWidget), "SelectionButton")?.GetValue(widget) as Button;
                var face = pick != null ? pick.GetComponent<Image>() : null;
                if (face != null && face != back)
                {
                    face.sprite = Rounded(8);
                    face.type = Image.Type.Sliced;
                    face.color = WardrobeLook.Tab;
                }
                var login = AccessTools.Field(typeof(UserRowWidget), "LoginText")?.GetValue(widget) as Text;
                if (login != null) login.color = away ? WardrobeLook.Faint : WardrobeLook.Bright;
                var level = AccessTools.Field(typeof(UserRowWidget), "LevelText")?.GetValue(widget) as Text;
                if (level != null) level.color = WardrobeLook.Faint;
                var clan = AccessTools.Field(typeof(UserRowWidget), "ClanIconImage")?.GetValue(widget) as Image;
                if (clan != null) clan.enabled = !Quickslots.Faded(clan.sprite);
            }
            catch (Exception e) { Plugin.Caught("[online] row styling: " + e.Message); }
        }

        internal static void MarkAway(UserRowWidget widget, bool away)
        {
            if (widget == null || !away) return;
            try
            {
                var fade = widget.GetComponent<CanvasGroup>();
                if (fade == null) fade = widget.gameObject.AddComponent<CanvasGroup>();
                fade.alpha = 0.42f;
                fade.blocksRaycasts = true;
                fade.interactable = true;
                var label = AccessTools.Field(typeof(UserRowWidget), "LoginText")?.GetValue(widget) as Text;
                if (label != null) label.color = new Color32(150, 150, 150, 255);
            }
            catch (Exception e) { Plugin.Caught("[online] afk mark: " + e.Message); }
        }

        internal static void Extras(UserRowInfoMessage row)
        {
            try
            {
                if (row == null || string.IsNullOrEmpty(row.Login)) return;
                var p = OnlineList.ByLogin(row.Login);
                if (p == null) return;
                var full = Row(p);
                if (!row.ClassId.HasValue) row.ClassId = full.ClassId;
                if (row.ClanIcon == null && !row.ClanIconCode.HasValue)
                {
                    row.ClanIcon = full.ClanIcon;
                    row.ClanIconCode = full.ClanIconCode;
                }
                if (!row.Rank.HasValue) row.Rank = full.Rank;
                row.RightsIcon = full.RightsIcon;
                row.Vip = full.Vip;
                row.Dealer = full.Dealer;
            }
            catch (Exception e) { Plugin.Caught("[online] row extras: " + e.Message); }
        }

        private static bool InAtlas(string sprite)
        {
            if (string.IsNullOrEmpty(sprite)) return false;
            KeyValuePair<bool, float> known;
            if (Atlas.TryGetValue(sprite, out known) && (known.Key || Time.unscaledTime - known.Value < 30f)) return known.Key;
            bool found = false;
            try
            {
                var s = AtlasUtils.GetUserRowIcon(sprite);
                found = s != null && s.name != "unknown";
            }
            catch (System.Exception slip) { Plugin.Slip("[OnlineWindow.Rows]", slip); }
            Atlas[sprite] = new KeyValuePair<bool, float>(found, Time.unscaledTime);
            return found;
        }

        internal static UserRowInfoMessage Row(OnlinePlayer p)
        {
            var m = new UserRowInfoMessage(p.Id, p.Login, p.Level);
            int code;
            string sprite;
            if (OnlineList.ClanSprite(p.Clan, out sprite) && (InAtlas(sprite) || !ClanPics.Missing(sprite))) m.ClanIcon = sprite;
            else if (OnlineList.ClanCode(p.Clan, out code)) m.ClanIconCode = code;
            m.RightsIcon = RightsSprite(p.Rights);
            if (p.Vip) m.Vip = true;
            if (p.Dealer) m.Dealer = true;
            if (p.Rank > 0) m.Rank = p.Rank;
            if (p.Away) m.IsAway = true;
            int cid;
            if (ClassByName.TryGetValue(Norm(p.Class), out cid)) m.ClassId = cid;
            return m;
        }

        private static string RightsSprite(string rights)
        {
            if (string.IsNullOrEmpty(rights)) return null;
            string found;
            if (RightsNames.TryGetValue(rights, out found)) return found;
            found = null;
            foreach (var name in new[] { rights, "AdminIcon", "ModerIcon", "ModeratorIcon", "OperatorIcon", "OpIcon", "HelperIcon", "InfoIcon", "SupportIcon" })
            {
                try
                {
                    var s = AtlasUtils.GetUserRowIcon(name);
                    if (s != null && s.name != "unknown") { found = name; break; }
                }
                catch (System.Exception slip) { Plugin.Slip("[OnlineWindow.Rows]", slip); }
            }
            RightsNames[rights] = found;
            Plugin.Trace("[online] rights icon '" + rights + "' → " + (found ?? "none"));
            return found;
        }

        private static string Norm(string s) => (s ?? "").Trim().ToLowerInvariant().Replace('ё', 'е');

        private static string Key(OnlinePlayer p)
        {
            if (p.Search == null) p.Search = Norm(p.Login);
            return p.Search;
        }

        private static Dictionary<string, int> BuildClasses()
        {
            var d = new Dictionary<string, int>();
            string[][] names =
            {
                new[] { "рейнджер", "стрелок", "лучник", "егерь", "снайпер", "древний", "завоеватель" },
                new[] { "варвар", "рубака", "гладиатор", "берсерк", "вождь", "жнец", "атаман" },
                new[] { "мастер щита", "щитоносец", "легионер", "центурион", "чемпион", "монолит", "полководец" },
                new[] { "джаггернаут", "защитник", "гвардеец", "рыцарь", "кавалер", "титан", "исполин" },
                new[] { "жрец", "священник", "клирик", "крестоносец", "паладин", "епископ", "кардинал" },
                new[] { "маг", "посвященный", "аколит", "адепт", "магистр", "патриарх", "властелин" },
            };
            for (int i = 0; i < names.Length; i++)
                foreach (var n in names[i]) d[n] = i + 1;
            return d;
        }
    }
}
