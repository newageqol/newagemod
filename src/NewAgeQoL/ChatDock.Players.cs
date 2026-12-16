using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using TMPro;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.Chat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class ChatDock
    {
        private static void ListAim(bool force)
        {
            if (_listTabsRt == null || _boxRt == null) return;
            bool down = SideButtons.InCombat() || _scene == MapScene;
            if (!force && down == _listDown) return;
            _listDown = down;
            float lift = down ? TabHigh : 0f;
            if (down)
                OnlineWindow.Place(_listTabsRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-(Pad + ListWidth), -(Pad + TabHigh)), new Vector2(-Pad, -Pad));
            else
                OnlineWindow.Place(_listTabsRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-(Pad + ListWidth), 0f), new Vector2(-Pad, TabHigh));
            _boxRt.offsetMax = new Vector2(-Pad, -(Pad + ClockHigh + 2f + lift));
            if (_count != null)
            {
                _count.rectTransform.offsetMin = new Vector2(-(Pad + ListWidth - 6f), -(Pad + ClockHigh + lift));
                _count.rectTransform.offsetMax = new Vector2(-(Pad + 20f), -(Pad + lift));
            }
            foreach (var tab in ListSheets)
            {
                var back = tab != null ? tab.GetComponent<Image>() : null;
                if (back != null) back.sprite = Hood(down);
            }
        }

        private static void Players(RectTransform host)
        {
            var box = new GameObject("players", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            box.transform.SetParent(host, false);
            var brt = (RectTransform)box.transform;
            _boxRt = brt;
            OnlineWindow.Place(brt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-(Pad + ListWidth), Pad + Sink + InputHeight + 4f), new Vector2(-Pad, -(Pad + ClockHigh + 2f)));
            _clock = OnlineWindow.Label(host, "", 11, FontStyle.Bold, WardrobeLook.Label);
            _clock.alignment = TextAnchor.MiddleRight;
            _clock.raycastTarget = false;
            _clock.horizontalOverflow = HorizontalWrapMode.Overflow;
            _clock.verticalOverflow = VerticalWrapMode.Overflow;
            var shade = _clock.gameObject.AddComponent<Shadow>();
            shade.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shade.effectDistance = new Vector2(1f, -1f);
            OnlineWindow.Place(_clock.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-(Pad + 44f), Pad + Sink), new Vector2(-(Pad + 2f), Pad + Sink + InputHeight));
            var back = box.GetComponent<Image>();
            back.color = WardrobeLook.Card;
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;

            var scroll = box.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 30f;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var rows = new GameObject("rows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            rows.transform.SetParent(box.transform, false);
            var rrt = (RectTransform)rows.transform;
            rrt.anchorMin = new Vector2(0f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;
            var group = rows.GetComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(4, 9, 0, 0);
            group.spacing = -4f;
            group.childAlignment = TextAnchor.UpperLeft;
            group.childControlWidth = false;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            var fit = rows.GetComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = rrt;
            scroll.viewport = brt;
            _rowsHost = rows.transform;
            Rail(box.transform, scroll);
            _count = OnlineWindow.Label(host, "", 10, FontStyle.Bold, WardrobeLook.Faint);
            _count.alignment = TextAnchor.MiddleLeft;
            _count.raycastTarget = false;
            _count.horizontalOverflow = HorizontalWrapMode.Overflow;
            _count.verticalOverflow = VerticalWrapMode.Overflow;
            OnlineWindow.Place(_count.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-(Pad + ListWidth - 6f), -(Pad + ClockHigh)), new Vector2(-(Pad + 20f), -Pad));

            try
            {
                var holder = VisualPrefabsHolder.Instance.ChatUserListPanelContentPrefab?.GetComponent<ChatUserListPanelContent>();
                _rowPrefab = holder != null
                    ? AccessTools.Field(typeof(ChatUserListPanelContent), "SmallUserRowPrefab")?.GetValue(holder) as GameObject
                    : null;
                _resolver = Controllers.Get<UserContextMenuController>()?.UserContextMenuResolver;
                Bind(0);
                if (_list > 0) Bind(_list);
            }
            catch (Exception e) { Plugin.Warn("[dock] player list: " + e.Message); }
            ListTabs(host);
        }

        private static void ListTabs(RectTransform host)
        {
            var row = new GameObject("listTabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(host, false);
            var strip = row.GetComponent<HorizontalLayoutGroup>();
            strip.spacing = 3f;
            strip.childAlignment = TextAnchor.MiddleLeft;
            strip.childControlWidth = true;
            strip.childControlHeight = true;
            strip.childForceExpandWidth = false;
            strip.childForceExpandHeight = true;
            ListSheets[0] = ListSheet(row.transform, Lang.T("Локация"), 0, 52f);
            ListSheets[1] = ListSheet(row.transform, Lang.T("Клан"), 1, 36f);
            ListSheets[2] = ListSheet(row.transform, Lang.T("Альянс"), 2, 46f);
            ListSheets[3] = ListSheet(row.transform, Lang.T("Друзья"), 3, 46f);
            _listTabsRt = (RectTransform)row.transform;
            ListAim(true);
            ShowList(_list);
        }

        private static Button ListSheet(Transform host, string title, int index, float width)
        {
            var button = Leaf(host, title, width, out var label);
            ListLabels[index] = label;
            button.onClick.AddListener(() => ShowList(index));
            return button;
        }

        private static void ShowList(int kind)
        {
            _list = kind;
            Hear();
            if (kind > 0) Bind(kind);
            for (int i = 0; i < ListLabels.Length; i++)
            {
                if (ListLabels[i] == null) continue;
                ListLabels[i].color = i == kind ? WardrobeLook.OnAccent : WardrobeLook.Label;
                var back = ListSheets[i] != null ? ListSheets[i].GetComponent<Image>() : null;
                if (back != null) back.color = i == kind ? WardrobeLook.Accent : WardrobeLook.Tab;
            }
            Refill();
        }

        private static ListWrapper<UserRowInfoMessage> Fetch(int kind)
        {
            var chat = DependencyContainer.GetContainer()?.Resolve<IChat>();
            if (chat == null) return null;
            if (kind == 1) return chat.GetUserList(EUserListType.PLAYER_LIST_CLAN);
            if (kind == 2) return chat.GetUserList(EUserListType.PLAYER_LIST_ALIANCE);
            if (kind == 3) return chat.GetUserList(EUserListType.PLAYER_LIST_FRIENDS);
            return chat.PlayersOnLocation;
        }

        private static void Bind(int kind)
        {
            ListWrapper<UserRowInfoMessage> now = null;
            try { now = Fetch(kind); }
            catch (Exception e) { Plugin.Caught("[dock] list " + kind + ": " + e.Message); }
            var was = Lists[kind];
            if (was == now) return;
            if (was != null) was.OnChange -= ListHooks[kind];
            Lists[kind] = now;
            if (now != null) now.OnChange += ListHooks[kind];
        }

        private static void Unbind()
        {
            for (int i = 0; i < Lists.Length; i++)
            {
                if (Lists[i] != null) Lists[i].OnChange -= ListHooks[i];
                Lists[i] = null;
            }
        }

        private static void ListChanged(int kind)
        {
            if (kind == _list) Refill();
        }

        private static void Hear()
        {
            var nc = NetworkConnection.Instance;
            if (nc == null || !nc.IsConnected()) { _listHeard = null; return; }
            if (ReferenceEquals(_listHeard, nc)) return;
            nc.RemoveMessageListener(ResponseConsts.UNITY3D_PLAYER_LIST_RESPONSE, OnPlayerList);
            nc.AddMessageListener(ResponseConsts.UNITY3D_PLAYER_LIST_RESPONSE, OnPlayerList);
            _listHeard = nc;
        }

        private static void OnPlayerList(object message)
        {
            try
            {
                var m = message as PlayerListResponseMessage;
                if (m == null || _list == 0) return;
                int want = _list == 1 ? (int)EUserListType.PLAYER_LIST_CLAN
                    : _list == 2 ? (int)EUserListType.PLAYER_LIST_ALIANCE
                    : (int)EUserListType.PLAYER_LIST_FRIENDS;
                if (m.Type == want) _listDue = Time.frameCount;
            }
            catch (Exception e) { Plugin.Caught("[dock] response 460: " + e.Message); }
        }

        private static void Freshen()
        {
            Hear();
            if (_list == 0 || Time.unscaledTime < _listAt) return;
            _listAt = Time.unscaledTime + 5f;
            var was = Lists[_list];
            Bind(_list);
            if (Lists[_list] != was) Refill();
        }

        private static void Rebind()
        {
            try
            {
                Bind(0);
                if (_list > 0) Bind(_list);
                _resolver = Controllers.Get<UserContextMenuController>()?.UserContextMenuResolver;
                Refill();
                Show(_tab);
            }
            catch (Exception e) { Plugin.Caught("[dock] list rebuild: " + e.Message); }
        }

        private static float MenuScale => Dialogs.Scale;

        private static void Menu(int id, string login)
        {
            try
            {
                if (_view == null || _resolver == null) return;
                var data = new UserContextMenuData(id, login);
                CloseMenus();
                var stage = SideButtons.Area();
                ContextMenu.ShowContextMenu(stage != null ? stage.gameObject : _view.gameObject, _resolver, data, EContextMenuSide.Left);
                var at = (Vector2)Input.mousePosition;
                at.x += 8f;
                Soon(at);
            }
            catch (Exception e) { Plugin.Caught("[dock] nick menu: " + e.Message); }
        }

        private static void Nudge(GameObject row)
        {
            var rrt = row != null ? row.transform as RectTransform : null;
            if (rrt == null) return;
            var corners = new Vector3[4];
            rrt.GetWorldCorners(corners);
            var screen = RectTransformUtility.WorldToScreenPoint(null, corners[1]);
            screen.x -= 6f;
            Soon(screen);
        }

        internal static void Dressed()
        {
            if (Time.unscaledTime - _menuAtTime > 3f) return;
            Nudge(_menuAt);
        }

        private static void Soon(Vector2 screen)
        {
            _menuAt = screen;
            _menuAtTime = Time.unscaledTime;
            Nudge(screen);
            if (Plugin.Instance != null) Plugin.Instance.StartCoroutine(Settle(screen));
        }

        private static System.Collections.IEnumerator Settle(Vector2 screen)
        {
            yield return null;
            Nudge(screen);
        }

        private static void Nudge(Vector2 screen)
        {
            try
            {
                var menu = UnityEngine.Object.FindObjectOfType<ContextMenu>();
                var mrt = menu != null ? menu.transform as RectTransform : null;
                if (mrt == null) return;
                var canvas = mrt.GetComponentInParent<Canvas>();
                var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                var parent = mrt.parent as RectTransform;
                Vector3 world;
                if (parent == null || !RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, screen, cam, out world)) return;
                mrt.pivot = new Vector2(1f, 0f);
                mrt.localScale = new Vector3(MenuScale, MenuScale, 1f);
                mrt.position = world;
                var lift = mrt.GetComponent<Canvas>();
                if (lift == null)
                {
                    lift = mrt.gameObject.AddComponent<Canvas>();
                    mrt.gameObject.AddComponent<GraphicRaycaster>();
                }
                lift.overrideSorting = true;
                lift.sortingOrder = 300;
                var skin = mrt.GetComponent<Image>();
                if (skin != null && skin.sprite != null && skin.sprite.name != "round8")
                {
                    Plugin.Trace("[dock] menu background: " + skin.sprite.name + ", type " + skin.type);
                    skin.sprite = OnlineWindow.Rounded(8);
                    skin.type = Image.Type.Sliced;
                }
                var told = new StringBuilder();
                if (mrt.parent != null)
                    foreach (Transform kin in mrt.parent)
                    {
                        if (kin == null || kin == mrt) continue;
                        string mark = kin.name;
                        told.Append("[sibling ").Append(mark).Append("] ");
                        if (mark.IndexOf("arrow", StringComparison.OrdinalIgnoreCase) >= 0 || mark.IndexOf("pointer", StringComparison.OrdinalIgnoreCase) >= 0)
                            kin.gameObject.SetActive(false);
                    }
                foreach (var art in mrt.GetComponentsInChildren<Image>(true))
                {
                    if (art == null || art.transform == mrt) continue;
                    string tag = art.gameObject.name + (art.sprite != null ? "=" + art.sprite.name : "");
                    told.Append(tag).Append(' ');
                    if (tag.IndexOf("arrow", StringComparison.OrdinalIgnoreCase) >= 0
                        || tag.IndexOf("pointer", StringComparison.OrdinalIgnoreCase) >= 0
                        || tag.IndexOf("tail", StringComparison.OrdinalIgnoreCase) >= 0
                        || tag.IndexOf("tri", StringComparison.OrdinalIgnoreCase) >= 0
                        || tag.IndexOf("strelk", StringComparison.OrdinalIgnoreCase) >= 0
                        || tag.IndexOf("corner", StringComparison.OrdinalIgnoreCase) >= 0)
                        art.enabled = false;
                }
                Plugin.Trace("[dock] menu parts: " + told);
                Plugin.Trace("[dock] player menu: canvas " + (canvas != null ? canvas.name + " order " + canvas.sortingOrder : "none"));
            }
            catch (Exception e) { Plugin.Caught("[dock] menu shift: " + e.Message); }
        }

        private static void Shrink(GameObject go)
        {
            var rt = go.transform as RectTransform;
            if (rt == null) return;
            float wide = (ListWidth - 13f) / RowScale;
            var size = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            size.preferredHeight = RowHigh;
            size.minHeight = RowHigh;
            size.flexibleHeight = 0f;
            size.preferredWidth = wide;
            size.minWidth = wide;
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(wide, RowHigh / RowScale);
            rt.localScale = new Vector3(RowScale, RowScale, 1f);
        }

        private static void Rail(Transform host, ScrollRect scroll)
        {
            var go = new GameObject("rail", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            go.transform.SetParent(host, false);
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-6f, 4f), new Vector2(-2.5f, -4f));
            var back = go.GetComponent<Image>();
            back.color = WardrobeLook.Field;
            back.sprite = OnlineWindow.Rounded(8);
            back.type = Image.Type.Sliced;
            var slide = new GameObject("slide", typeof(RectTransform));
            slide.transform.SetParent(go.transform, false);
            OnlineWindow.Place((RectTransform)slide.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var grip = new GameObject("grip", typeof(RectTransform), typeof(Image));
            grip.transform.SetParent(slide.transform, false);
            OnlineWindow.Place((RectTransform)grip.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var art = grip.GetComponent<Image>();
            art.color = WardrobeLook.FieldEdge;
            art.sprite = OnlineWindow.Rounded(8);
            art.type = Image.Type.Sliced;
            var bar = go.GetComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = (RectTransform)grip.transform;
            bar.targetGraphic = art;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private static bool Peek
        {
            get { try { return Spectate.Peeking; } catch { return false; } }
        }

        private static List<UserRowInfoMessage> Cast()
        {
            Watched.Clear();
            try
            {
                Remember();
                var cd = FighterHint.Cd();
                bool fallen = false;
                foreach (var one in Seen.Values)
                {
                    if (!Standing(cd, one.UserId))
                    {
                        fallen = true;
                        if (Offline(one.UserId)) continue;
                    }
                    var row = new UserRowInfoMessage(one.UserId, one.Login, one.Level);
                    Cards.Dress(row);
                    OnlineWindow.Extras(row);
                    Watched.Add(row);
                }
                Watched.Sort((a, b) => string.Compare(a.Login, b.Login, StringComparison.CurrentCultureIgnoreCase));
                if (fallen) Recheck();
            }
            catch (Exception e) { Plugin.Caught("[dock] fight roster: " + e.Message); }
            return Watched;
        }

        private static bool Standing(ICombatData cd, int id)
        {
            return cd != null && cd.Characters != null && cd.Characters.ContainsKey(id);
        }

        private static bool Offline(int id)
        {
            return OnlineList.Age >= 0 && OnlineList.ById(id) == null;
        }

        private static void Recheck()
        {
            int age = OnlineList.Age;
            if (age >= 0 && age < OnlineEvery) return;
            if (OnlineList.Busy || Time.unscaledTime - _onlineAt < OnlineEvery) return;
            _onlineAt = Time.unscaledTime;
            OnlineList.Refresh();
        }

        private static void Remember()
        {
            if (!SideButtons.InCombat()) { Seen.Clear(); _seenFight = null; return; }
            var cd = FighterHint.Cd();
            if (cd == null || cd.Characters == null) return;
            if (!ReferenceEquals(cd, _seenFight)) { Seen.Clear(); _seenFight = cd; }
            foreach (var pair in cd.Characters)
            {
                var one = pair.Value;
                if (one == null || one.UserId <= 0 || string.IsNullOrEmpty(one.Login)) continue;
                Seen[one.UserId] = one;
            }
        }

        internal static void Fallen(CombatData cd, AbstractCharacter one)
        {
            if (cd == null || one == null || one.UserId <= 0 || string.IsNullOrEmpty(one.Login)) return;
            if (!ReferenceEquals(cd, _seenFight)) { Seen.Clear(); _seenFight = cd; }
            Seen[one.UserId] = one;
        }

        private static void Watch()
        {
            try { Remember(); }
            catch (Exception e) { Plugin.Caught("[dock] fight roster: " + e.Message); }
            if (!Peek || _list != 0) { if (_castMark != 0) { _castMark = 0; Refill(); } return; }
            int mark = 0;
            try
            {
                foreach (var id in Seen.Keys) mark = mark * 31 + id;
                mark = mark * 31 + Cards.Stamp;
                mark = mark * 31 + OnlineList.Version;
            }
            catch (System.Exception slip) { Plugin.Slip("[ChatDock.Players]", slip); }
            if (mark == _castMark) return;
            _castMark = mark;
            Refill();
        }

        private static void Count()
        {
            if (_count == null) return;
            if (Peek && _list == 0)
            {
                string watching = Lang.F("в бою: {0}", Cast().Count);
                if (_count.text != watching) _count.text = watching;
                return;
            }
            var list = Lists[_list];
            string line = ListCaptions[_list] + (list != null && list.Content != null ? list.Content.Count : 0);
            if (_count.text != line) _count.text = line;
        }

        private static void Refill()
        {
            try
            {
                Count();
                if (_rowsHost == null || _rowPrefab == null) return;
                bool cast = Peek && _list == 0;
                var list = Lists[_list];
                for (int i = _rowsHost.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.Destroy(_rowsHost.GetChild(i).gameObject);
                if (!cast && list == null) return;

                foreach (var player in (cast ? (IEnumerable<UserRowInfoMessage>)Cast() : list.Content))
                {
                    if (player == null) continue;
                    var row = player;
                    var go = UnityEngine.Object.Instantiate(_rowPrefab, _rowsHost, false);
                    go.SetActive(true);
                    Shrink(go);
                    var widget = go.GetComponent<UserRowWidget>();
                    if (widget == null) continue;
                    widget.Data = row;
                    Plain(widget, row.IsAway == true);
                    OnlineWindow.MarkAway(widget, row.IsAway == true);
                    widget.OnItemClickDelegate = item => RowClick(row.UserId, row.Login);
                    widget.OnRightButtonClickDelegate = item =>
                    {
                        try
                        {
                            CloseMenus();
                            var stage = SideButtons.Area();
                            ContextMenu.ShowContextMenu(stage != null ? stage.gameObject : go, _resolver, item.Data, EContextMenuSide.Left);
                            Nudge(go);
                        }
                        catch (Exception e) { Plugin.Caught("[dock] player menu: " + e.Message); }
                    };
                }
            }
            catch (Exception e) { Plugin.Caught("[dock] list rows: " + e.Message); }
        }

        private static void RowClick(int id, string login)
        {
            float now = Time.unscaledTime;
            bool twice = id == _rowLastId && now - _rowLastAt <= 0.35f;
            _rowLastId = twice ? 0 : id;
            _rowLastAt = now;
            if (!twice)
            {
                Recipient(id, login);
                return;
            }
            try
            {
                var info = Controllers.Get<UserInfoWindowController>();
                if (info == null) return;
                info.ShowUserInfoDialog(id, login);
                Plugin.Trace("[dock] double click on player " + login + " - info opened");
            }
            catch (Exception e) { Plugin.Caught("[dock] player info: " + e.Message); }
        }

        private static void Plain(UserRowWidget widget, bool away)
        {
            try
            {
                var back = widget.GetComponent<Image>();
                if (back != null) back.color = Clear;
                var pick = AccessTools.Field(typeof(UserRowWidget), "SelectionButton")?.GetValue(widget) as Button;
                var face = pick != null ? pick.GetComponent<Image>() : null;
                if (face != null && face != back) face.color = Clear;
                var login = AccessTools.Field(typeof(UserRowWidget), "LoginText")?.GetValue(widget) as Text;
                if (login != null) login.color = away ? WardrobeLook.Faint : WardrobeLook.Bright;
                var level = AccessTools.Field(typeof(UserRowWidget), "LevelText")?.GetValue(widget) as Text;
                if (level != null) level.color = WardrobeLook.Faint;
            }
            catch (Exception e) { Plugin.Caught("[dock] player row styling: " + e.Message); }
        }
    }
}
