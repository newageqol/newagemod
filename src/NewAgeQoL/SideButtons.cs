using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class SideButtons
    {
        private class Entry
        {
            internal string Name;
            internal System.Func<string> Hint;
            internal GameObject Go;
            internal Image Icon;
            internal Image Frame;
            internal Text Count;
            internal System.Func<bool> Enabled;
            internal System.Func<Sprite> Sprite;
            internal System.Func<string> Art;
            internal Image Back;
            internal System.Func<string> Badge;
            internal System.Func<string> Word;
            internal Text Said;
            internal bool WhiteBadge;
            internal System.Action Click;
            internal System.Action<RectTransform> RightClick;
            internal System.Func<bool> Usable;
            internal float PressAt;
            internal int Col;
            internal bool Right;
            internal bool Pop;
            internal bool Fight;
            internal int Order;
            internal int Seat;
            internal int FightSeat = -1;
            internal bool Glows;
        }

        private static readonly List<Entry> Buttons = new List<Entry>
        {
            new Entry
            {
                Name = "QoLBagButton",
                Art = () => "btn_bag",
                Col = 3,
                Fight = true,
                Hint = () => Lang.T("Инвентарь") + Hotkeys.Tail("win:inventory"),
                Sprite = () => LeftColumn.MenuSprite("InventoryMenuButton") ?? MenuIcon(UserMenuController.ETabs.Inventory),
                Click = () =>
                {
                    try { Spells.Menu(UserMenuController.ETabs.Inventory); }
                    catch (System.Exception e) { Plugin.Warn("[buttons] bag: " + e.Message); }
                },
            },
            new Entry
            {
                Name = "QoLLeaveWatch",
                Art = () => "btn_leave",
                Col = 3,
                Fight = true,
                Order = 120,
                Hint = () => Spectate.Peeking ? Lang.T("Выйти из просмотра боя") : Lang.T("Выйти из боя"),
                Enabled = () => Spectate.Peeking || Spectate.Rotted,
                Sprite = () => Pick("backward", 4),
                Click = () =>
                {
                    try { Spectate.Exit(); }
                    catch (System.Exception e) { Plugin.Warn("[buttons] leave spectate: " + e.Message); }
                },
            },
            new Entry
            {
                Name = "QoLSpellButton",
                Art = () => "btn_spells",
                Col = 3,
                Fight = true,
                FightSeat = 3,
                Hint = () => Lang.T("Книга магии") + Hotkeys.Tail("win:spells"),
                Sprite = () => MenuIcon(UserMenuController.ETabs.SpellBook),
                Click = Spells.Open,
            },
            new Entry
            {
                Name = "QoLOnlineButton",
                Art = () => "btn_online",
                Col = 3,
                Fight = true,
                Order = 90,
                Hint = () => Lang.T("Кто в игре") + OnlineWindow.KeyHint(),
                Sprite = () => Pick(1, "assassin_list", "friends", "clan"),
                Badge = () => OnlineList.Busy ? "…" : "",
                Click = OnlineWindow.Toggle,
            },
            new Entry
            {
                Name = "QoLDailyButton",
                Art = () => "btn_daily",
                Col = 3,
                Fight = true,
                FightSeat = 1,
                Hint = () => Lang.T("Ежедневные задания") + Hotkeys.Tail("win:daily"),
                Sprite = () => LeftColumn.MenuSprite("DailyQuestsButton"),
                Click = () =>
                {
                    try { DependencyContainer.GetContainer()?.Resolve<DailyTasksWindowController>()?.OpenByButton(); }
                    catch (System.Exception e) { Plugin.Warn("[buttons] dailies: " + e.Message); }
                },
            },
            new Entry
            {
                Name = "QoLQuestButton",
                Art = () => "btn_quests",
                Col = 3,
                Fight = true,
                FightSeat = 2,
                Hint = () => Lang.T("Задания") + Hotkeys.Tail("win:quests"),
                Sprite = QuestBoard.Icon,
                Badge = () => QuestBoard.All.Count > 0 ? QuestBoard.All.Count.ToString() : "",
                Click = QuestWindow.Toggle,
            },
            new Entry
            {
                Name = HaulPanel.ButtonName,
                Art = () => "btn_haul",
                Col = 3,
                Order = 95,
                Hint = HaulPanel.Hint,
                Sprite = Icons.Bag,
                Click = HaulPanel.Click,
            },
            new Entry
            {
                Name = "QoLSetupButton",
                Art = () => "btn_setup",
                Col = 3,
                Fight = true,
                Order = 99,
                Glows = true,
                Hint = () => Lang.T("Настройки игры"),
                Sprite = () => LeftColumn.MenuSprite("SetupMenuButton"),
                Click = () =>
                {
                    try { DependencyContainer.GetContainer()?.Resolve<SetupDialogController>()?.ShowSetupDialog(); }
                    catch (System.Exception e) { Plugin.Warn("[buttons] game settings: " + e.Message); }
                },
            },
            new Entry
            {
                Name = "QoLTownButton",
                Art = () => "btn_town",
                Right = true,
                Col = 0,
                Hint = () => Artifacts.Busy ? Lang.T("Идёт работа с хранилищем")
                           : TownWalk.Busy ? Lang.T("Уже иду")
                           : Lang.T("Вернуться в Иллениум"),
                Enabled = () => !ClaimLocked(),
                Usable = () => !Artifacts.Busy && !TownWalk.Busy && !Teleports.Busy,
                Sprite = () => Pick("toTheCity", 4),
                Click = GoHome,
            },
            new Entry
            {
                Name = "QoLArtifactButton",
                Art = () => Artifacts.HasStash ? "btn_stash_get" : "btn_stash_put",
                Right = true,
                Col = 0,
                Hint = () => Artifacts.HasStash
                    ? Manikin.Filled().Count > 1 ? Lang.T("Вернуть основной набор или сменить запасной") : Lang.T("Вернуть основной набор")
                    : Lang.T("Надеть запасной набор"),
                Enabled = () => !ClaimLocked(),
                Sprite = () => Artifacts.HasStash ? Pick("storage_get", 13) : Pick("storage_put", 14),
                Click = () =>
                {
                    if (Artifacts.Busy) return;
                    Travel.Cancel(Lang.T("занялся вещами"));
                    if (ManikinChoice.Offer()) return;
                    if (Artifacts.HasStash) Artifacts.Restore();
                    else Artifacts.Stash();
                },
            },
            new Entry
            {
                Name = Workshop.ButtonName,
                Art = () => "btn_workshop",
                Col = 3,
                Order = 4,
                Hint = () => Lang.T("Мастерская артефактов"),
                Enabled = () => !Workshop.Here(),
                Usable = () => !Workshop.Busy,
                Sprite = () => { var art = Pick("art_create", 13); return art != null ? art : Icons.Spark(); },
                Click = Workshop.Toggle,
            },
            new Entry
            {
                Name = "QoLTravelButton",
                Art = () => "btn_travel",
                Right = true,
                Order = 9,
                Col = 2,
                Hint = () => Travel.Busy ? Lang.T("Идёт поход — можно выбрать другую точку") : Lang.T("Куда идти: список точек"),
                Enabled = () => Travel.Enabled && !ClaimLocked(),
                Sprite = () => Pick(1, "move5", "move3", "mines_attack", "assassinate"),
                Badge = () => Travel.Busy ? "▶" : "",
                Click = TravelMenu.Toggle,
            },
            new Entry
            {
                Name = GoName,
                Right = true,
                Col = 1,
                Hint = () => Lang.T("Руны портала"),
                Enabled = () => !ClaimLocked() && PopCount() > 0,
                Sprite = GoIcon,
                Badge = () => Teleports.Busy ? "▶" : "",
                WhiteBadge = true,
                Click = TogglePop,
            },
        };

        static SideButtons()
        {
            int at = Buttons.FindIndex(b => b.Name == GoName);
            for (int i = 0; i < Flasks.Rows; i++)
            {
                int row = i;
                Buttons.Insert(at + i, new Entry
                {
                    Name = "QoLFlaskButton" + row,
                    Right = true,
                    Col = 1,
                    Hint = () => Flasks.Shown(row) ? Flasks.Hint(row) : Lang.F(row < 3 ? "{0}: банка не выбрана — щёлкни, чтобы выбрать" : "{0}: заряд не выбран — щёлкни, чтобы выбрать", Flasks.Title(row)),
                    Badge = () => Flasks.Busy(row) ? "…" : Flasks.Shown(row) ? Flasks.Badge(row) : "",
                    Word = () => Flasks.Shown(row) ? null : Flasks.Word(row),
                    WhiteBadge = true,
                    Usable = () => !Flasks.Busy(row) && !Artifacts.Busy,
                    Sprite = () => Flasks.Icon(row),
                    Click = () =>
                    {
                        if (Flasks.Shown(row)) Flasks.Use(row);
                        else FlaskPicker.Near(row, ButtonRect("QoLFlaskButton" + row));
                    },
                    RightClick = r => FlaskPicker.Near(row, r),
                });
            }
            foreach (int one in Teleports.Runes)
            {
                int rune = one;
                Buttons.Add(new Entry
                {
                    Name = "QoLRuneButton" + rune,
                    Pop = true,
                    Col = 1,
                    Hint = () => Teleports.Hint(rune),
                    Badge = () => Teleports.Running(rune) ? "▶" : "",
                    WhiteBadge = true,
                    Usable = () => !Teleports.Busy,
                    Enabled = () => Teleports.Has(rune) && !ClaimLocked(),
                    Sprite = () => Teleports.Icon(rune),
                    Click = () => Teleports.Click(rune),
                });
            }
            for (int i = 0; i < Buttons.Count; i++) Buttons[i].Seat = i;
        }

        private const string GoName = "QoLGoButton";
        private const int PopColumns = 4;
        private const string PortalFace = "Portal_ava_small";

        private static bool _popOpen;
        private static RectTransform _panelPop;

        private static int PopCount()
        {
            int count = 0;
            foreach (var b in Buttons) if (b.Pop && Alive(b)) count++;
            return count;
        }

        private static Sprite _portal;

        private static Sprite GoIcon()
        {
            if (_portal == null || _portal.texture == null) _portal = OwnPortal();
            if (_portal != null && _portal.texture != null) return _portal;
            foreach (int rune in Teleports.Runes)
                if (Teleports.Has(rune))
                {
                    var icon = Teleports.Icon(rune);
                    if (icon != null && icon.texture != null) return icon;
                }
            return null;
        }

        private static Sprite OwnPortal()
        {
            try
            {
                var tex = Baked.Get("portal_face", Application.version + "|" + PortalFace, () =>
                {
                    Sprite face = null;
                    try { face = AtlasUtils.GetNpcAvatar(PortalFace); }
                    catch (System.Exception slip) { Plugin.Slip("[SideButtons]", slip); }
                    return Ok(face) && face.texture != null ? Copy(face) : null;
                });
                if (tex == null) return null;
                tex.name = "QoLPortalFace";
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                var art = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                art.name = PortalFace;
                art.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return art;
            }
            catch (System.Exception e) { Plugin.Caught("[side] portal icon: " + e.Message); return null; }
        }

        private static Texture2D Copy(Sprite game)
        {
            Rect box = game.textureRect;
            var source = game.texture;
            int w = Mathf.Max(1, Mathf.RoundToInt(box.width));
            int h = Mathf.Max(1, Mathf.RoundToInt(box.height));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var was = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt, new Vector2(box.width / source.width, box.height / source.height), new Vector2(box.x / source.width, box.y / source.height));
                RenderTexture.active = rt;
                var copy = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                copy.Apply(false, false);
                return copy;
            }
            finally
            {
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static void TogglePop()
        {
            if (_popOpen) { ClosePop(); return; }
            _popOpen = true;
            _next = 0f;
            HideHint();
        }

        internal static void ClosePop()
        {
            if (!_popOpen) return;
            _popOpen = false;
            _next = 0f;
            HideHint();
            if (_panelPop != null && _panelPop.gameObject.activeSelf) _panelPop.gameObject.SetActive(false);
            foreach (var b in Buttons)
                if (b.Pop && b.Go != null && b.Go.activeSelf) b.Go.SetActive(false);
        }

        private static bool Over(RectTransform rect)
        {
            if (rect == null || !rect.gameObject.activeInHierarchy) return false;
            var canvas = rect.GetComponentInParent<Canvas>();
            var root = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
            var eye = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(rect, Input.mousePosition, eye);
        }

        private static void PopInput()
        {
            if (!_popOpen) return;
            if (!InWorld() || InCombat() || ClaimLocked() || PopCount() == 0) { ClosePop(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { ClosePop(); return; }
            if (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1)) return;
            if (Over(_panelPop) || Over(ButtonRect(GoName))) return;
            ClosePop();
        }

        internal static float LeftWidth => _panel != null && _panel.gameObject.activeSelf ? _panel.sizeDelta.x : 0f;

        internal static RectTransform LeftPanel => _panel != null && _panel.gameObject.activeInHierarchy ? _panel : null;

        internal static RectTransform DockedPanel => _panelRight != null && _panelRight.gameObject.activeInHierarchy ? _panelRight : null;

        private static float Space()
        {
            var area = Area();
            if (area == null || area.rect.height < 100f) return 800f;
            return Mathf.Max(200f, area.rect.height - LeftColumn.TopHeight() - ChatDock.PanelHeight - Gap * 3f);
        }

        internal static RectTransform Area()
        {
            try
            {
                var view = BaseLocationView.GetInstance();
                var canvas = view != null ? view.MainCanvas : null;
                if (canvas == null)
                {
                    var go = GameObject.Find("Canvas");
                    canvas = go != null ? go.GetComponent<Canvas>() : null;
                }
                if (canvas == null) return null;
                var root = canvas.rootCanvas != null ? canvas.rootCanvas : canvas;
                return (RectTransform)root.transform;
            }
            catch { return null; }
        }

        private static Sprite MenuIcon(UserMenuController.ETabs tab)
        {
            try { return AtlasUtils.GetCharacterMenuLeftPanelTabs(tab); }
            catch { return null; }
        }

        private static float _next;

        private const float Flash = 0.13f;
        private static readonly Color Pressed = new Color(0.5f, 0.5f, 0.5f, 0.95f);

        private static void Poke(Entry entry)
        {
            if (entry == null) return;
            entry.PressAt = Time.unscaledTime;
            if (entry.Icon != null) entry.Icon.color = Pressed;
        }

        private static void Flashes()
        {
            float now = Time.unscaledTime;
            foreach (var b in Buttons)
            {
                if (b.PressAt <= 0f) continue;
                if (now - b.PressAt < Flash) continue;
                b.PressAt = 0f;
                if (b.Icon != null && b.Icon.color != Color.white) b.Icon.color = Color.white;
            }
        }

        internal static void Wake()
        {
            _next = 0f;
        }

        internal static void Tick()
        {
            Slide();
            PopInput();
            TravelMenu.Hover();
            Workshop.Hover();
            Flashes();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.2f;

            bool fight = InCombat();
            bool world = InWorld() && !fight;
            bool live = InWorld();
            var home = Host();
            if (home != _hostNow) { _hostNow = home; Rebuild(); }
            bool ready = live && home != null && home.rect.width > 2f;

            foreach (var b in Buttons)
            {
                bool want = ready && Shown(b);
                if (!want)
                {
                    if (b.Go != null) b.Go.SetActive(false);
                    continue;
                }
                if (b.Go == null) Create(b);
                if (b.Go == null) continue;
                string word = b.Word != null ? b.Word() : null;
                bool worded = !string.IsNullOrEmpty(word);
                var sprite = worded ? null : Tile(b) ?? b.Sprite();
                if (b.Icon != null)
                {
                    if (sprite != null && b.Icon.sprite != sprite) b.Icon.sprite = sprite;
                    bool drawn = !worded && b.Icon.sprite != null && b.Icon.sprite.texture != null;
                    if (b.Icon.enabled != drawn) b.Icon.enabled = drawn;
                }
                if (b.Said != null)
                {
                    if (b.Said.text != (word ?? "")) b.Said.text = word ?? "";
                    if (b.Said.enabled != worded) b.Said.enabled = worded;
                }
                if (b.Frame != null && b.Frame.enabled) b.Frame.enabled = false;

                var btn = b.Go.GetComponent<Button>();
                if (btn != null && !btn.interactable) btn.interactable = true;
                var tint = b.PressAt > 0f ? Pressed : Color.white;
                if (b.Icon != null && b.Icon.color != tint) b.Icon.color = tint;
                if (b.Back != null) Plate(b.Back, b.PressAt > 0f);
                if (b.Count != null && b.Badge != null)
                {
                    string badge = b.Badge();
                    if (b.Count.text != badge) b.Count.text = badge;
                }
            }
            Layout();
            Layer();
            foreach (var b in Buttons)
            {
                if (b.Go == null) continue;
                bool show = ready && Shown(b);
                if (show && !b.Go.activeSelf) b.Go.SetActive(true);
            }
            if (!ready)
            {
                if (_panel != null && _panel.gameObject.activeSelf) _panel.gameObject.SetActive(false);
                if (_panelRight != null && _panelRight.gameObject.activeSelf) _panelRight.gameObject.SetActive(false);
                if (_panelPop != null && _panelPop.gameObject.activeSelf) _panelPop.gameObject.SetActive(false);
            }
            TravelMenu.Tick(ready);
            Workshop.Tick(ready);
            UpdateStatus(world);
            if (!InWorld() || TravelMenu.Open || Workshop.Open) HideHint();
        }

        private static RectTransform _panel;
        private static RectTransform _panelRight;
        private static RectTransform _hostNow;

        private const int DeckHigh = 251;
        private static Canvas _deck;

        private static readonly System.Type[] ShopTypes =
        {
            typeof(ShopPanelContent), typeof(MagicShopPanelContent), typeof(TradePanelContentWindow), typeof(MarketProposalListGrid),
        };

        private static readonly List<CanvasGroup> Groups = new List<CanvasGroup>();
        private static Component _shop;
        private static float _shopAt;
        private static float _shopHot;
        private static float _shopWide;
        private static int _shopTurn;

        private const float SlideTime = 0.28f;
        private static RectTransform _slideLeft;
        private static RectTransform _slideRight;
        private static bool _wantAway;
        private static float _away;

        private static bool _told;
        private static float _bareSince = -1f;
        private static int _bareFrame = -1;
        private static bool _bare;
        private static CanvasGroup _deckGroup;

        private static readonly System.Reflection.FieldInfo SnapshotCamera = HarmonyLib.AccessTools.Field(typeof(BackgroundScreenshotMaker), "_renderCamera");
        private static Camera _borrowed;
        private static Component _snap;
        private static float _borrowUntil;

        private static readonly List<Entry> Order = new List<Entry>();
        private static bool _orderFight;

        private static readonly System.Comparison<Entry> ByOrder = (a, b) =>
            a.Order != b.Order ? a.Order.CompareTo(b.Order) : SeatOf(a, _orderFight).CompareTo(SeatOf(b, _orderFight));

        private const float FightTop = 12f;





        private const int PerColumn = 2;
        private const float Gap = 8f;
        private const float Pad = 7f;

        private static Text _status;

        private static Text _hint;

        private static Sprite _edge;
        private static float _edgeAt = -10f;

        private static float _cellSide = 64f;

        private static readonly Color Held = WardrobeLook.Mix(WardrobeLook.Button, Color.black, 0.35f);

        private const int TournamentWait = 335;

        private static string _scene;
        private static bool _sceneHooked;
        private static float _sceneAt;
        private static readonly Dictionary<int, string> SceneNames = new Dictionary<int, string>();
        private static readonly MethodInfo SceneNameOf = HarmonyLib.AccessTools.Method(typeof(SceneWorkFlow), "GetSceneName");
    }
}
