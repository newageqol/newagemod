using System;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Manikin
    {
        private const float PanelW = 460f;
        private const float PanelH = 760f;
        private const float GridTop = 132f;
        private const int MaxKits = 6;
        private const float Cell = 58f;
        private const float Gap = 6f;
        private const int Cols = 6;
        private const int Rows = 7;



        private static readonly int[] LeftOrder = { 1, 3, 6, 25, 26, 7, 8 };
        private static readonly int[] RightOrder = { 2, 5, 4, 13, 14, 9, 10 };
        private static readonly int[] WeaponOrder = { 20, 19, 12, 11 };
        private static readonly int[] RelicOrder = { 15, 16, 17, 18, 21, 22, 23, 24 };
        private static readonly int[][] Groups =
        {
            new[] { 7, 8, 9, 10 },
            new[] { 25, 26 },
            new[] { 15, 16, 17, 18 },
            new[] { 21, 22, 23, 24 }
        };

        private static readonly Dictionary<int, int> Wear = new Dictionary<int, int>();
        private static readonly Dictionary<int, InteractiveIcon> Icons = new Dictionary<int, InteractiveIcon>();

        private static GameObject _canvasGo;
        private static GameObject _panelGo;
        private static GameObject _slotsGo;
        private static Text _status;
        private static Text _count;
        private static GameObject _gridGo;
        private static bool _hooked;
        private static float _repaint;
        private static float _hookAt;
        private static int _shownSeen = -1;
        private static float _nextLook;
        private static int _builtFrame;

        internal static string SlotName(int slot)
        {
            switch (slot)
            {
                case 1: return Lang.T("шлем");
                case 2: return Lang.T("амулет");
                case 3: return Lang.T("доспех");
                case 4: return Lang.T("перчатки");
                case 5: return Lang.T("наручи");
                case 6: return Lang.T("пояс");
                case 7: case 8: case 9: case 10: return Lang.T("кольцо");
                case 11: return Lang.T("левая рука");
                case 12: return Lang.T("правая рука");
                case 13: return Lang.T("поножи");
                case 14: return Lang.T("сапоги");
                case 15: case 16: case 17: case 18: return Lang.T("реликвия");
                case 19: return Lang.T("запас: левая рука");
                case 20: return Lang.T("запас: правая рука");
                case 21: case 22: case 23: case 24: return Lang.T("запас: реликвия");
                case 25: case 26: return Lang.T("серьга");
                default: return Lang.F("слот {0}", slot);
            }
        }

        internal static void Forget()
        {
            ManikinChoice.Close();
            Close();
            Wear.Clear();
        }

        private static void Pack(Dictionary<int, int> map)
        {
            foreach (var group in Groups)
            {
                var things = new List<int>();
                foreach (int slot in group)
                {
                    int thing;
                    if (map.TryGetValue(slot, out thing) && thing > 0) things.Add(thing);
                    map.Remove(slot);
                }
                for (int i = 0; i < things.Count; i++) map[group[i]] = things[i];
            }
            Tidy(map);
        }

        private static void Tidy(Dictionary<int, int> map)
        {
            Hands(map, 11, 12);
            Hands(map, 19, 20);
        }

        private static readonly int[][] HandPairs = { new[] { 11, 12 }, new[] { 19, 20 } };

        private static bool TwoHand(int thing)
        {
            if (thing <= 0) return false;
            int sub = Flasks.SubTypeOf(thing);
            if (sub <= 0) return false;
            try { return ThingsHelper.GetHandType((EThingSubType)sub) == EHandType.TWO_HAND_WEAPON; }
            catch { return false; }
        }

        private static void Hands(Dictionary<int, int> map, int left, int right)
        {
            int l, r;
            map.TryGetValue(left, out l);
            map.TryGetValue(right, out r);
            if (TwoHand(r))
            {
                if (l > 0) Plugin.Trace("[kit] " + SlotName(left) + " dropped: " + SlotName(right) + " holds a two-handed weapon");
                map.Remove(left);
                return;
            }
            if (!TwoHand(l)) return;
            if (r > 0) Plugin.Trace("[kit] " + SlotName(right) + " dropped: two-handed weapon moved there from " + SlotName(left));
            map.Remove(left);
            map[right] = l;
        }

        private static void Pick(int slot, int thing)
        {
            foreach (var pair in HandPairs)
            {
                if (slot != pair[0] && slot != pair[1]) continue;
                if (TwoHand(thing))
                {
                    Wear.Remove(pair[0]);
                    Wear[pair[1]] = thing;
                    return;
                }
                if (slot == pair[0] && Wear.TryGetValue(pair[1], out int right) && TwoHand(right)) Wear.Remove(pair[1]);
            }
            Wear[slot] = thing;
        }

        internal static int Used(int thingId, int exceptSlot)
        {
            if (thingId <= 0) return 0;
            int count = 0;
            foreach (var pair in Wear)
                if (pair.Key != exceptSlot && pair.Value == thingId) count++;
            return count;
        }

        internal static bool Owns(Transform node)
        {
            if (node == null) return false;
            if (_slotsGo != null && node.IsChildOf(_slotsGo.transform)) return true;
            return _gridGo != null && node.IsChildOf(_gridGo.transform);
        }

        private static void Keep()
        {
            if (Plugin.CfgManikin == null) return;
            Store(_edit, Line(Wear));
        }

        internal static void Toggle()
        {
            if (_canvasGo != null) { Close(); return; }
            Open();
        }

        private static void Open()
        {
            try
            {
                _edit = Active;
                Wear.Clear();
                foreach (var pair in Saved(_edit)) Wear[pair.Key] = pair.Value;
                Keep();
                Build();
                Flasks.RequestScan();
                Artifacts.RequestWear();
                Artifacts.RequestStorage();
                Plugin.Trace("[kit] opened, at storage: " + (Artifacts.NearStorage() ? "yes" : "no")
                                    + ", storage items in memory " + Storage.Things().Count);
            }
            catch (Exception e) { Plugin.Fault("[manikin] window: " + e); Close(); }
        }

        internal static void Close()
        {
            if (_canvasGo != null) UnityEngine.Object.Destroy(_canvasGo);
            _canvasGo = null;
            _panelGo = null;
            _slotsGo = null;
            _gridGo = null;
            _status = null;
            _count = null;
            _tabsGo = null;
            _wipeText = null;
            _hooked = false;
            _shownSeen = -1;
            _nextLook = 0f;
            _noteStore = -1;
            _noteAt = 0f;
            Icons.Clear();
        }

        internal static bool EscapeClose()
        {
            if (_canvasGo == null) return false;
            Close();
            return true;
        }

        internal static void Tick()
        {
            ManikinPicker.Tick();
            ManikinChoice.Tick();
            if (_canvasGo == null) return;
            if (!_hooked) Hook();
            else
            {
                if (_repaint > 0f && Time.unscaledTime > _repaint) { _repaint = 0f; Paint(); }
                if (Time.unscaledTime >= _nextLook)
                {
                    _nextLook = Time.unscaledTime + 0.3f;
                    int shown = Drawable();
                    if (shown != _shownSeen) { _shownSeen = shown; Paint(); }
                }
            }
            if (Time.unscaledTime >= _noteAt)
            {
                _noteAt = Time.unscaledTime + 0.3f;
                var seen = Storage.Updated;
                long store = seen.HasValue ? seen.Value.Ticks : 0;
                if (store != _noteStore)
                {
                    _noteStore = store;
                    if (_status != null) _status.text = Note();
                }
            }
        }

        private static long _noteStore = -1;
        private static float _noteAt;

        private static string Note()
        {
            string dot = "<color=#E2B85C>•</color>  ";
            string br = System.Environment.NewLine;
            return "<color=#FF9A3C><b>" + Remembered() + "</b></color>" + br
                   + dot + Lang.T("Нажми на слот и выбери вещь: сумка, хранилище, надетое.") + br
                   + dot + Lang.T("Правая кнопка мыши по слоту — снять вещь из набора.") + br
                   + dot + Lang.T("Наденется само после сдачи вещей, снимется при возврате.") + br
                   + dot + Lang.T("Наборов несколько — кнопка хранилища спросит, какой надеть.");
        }

        private static string Remembered()
        {
            var at = Storage.Updated;
            if (!at.HasValue)
                return Lang.T("Хранилище ещё не запомнено: зайди в него один раз, и вещи оттуда появятся в выборе.");
            return Lang.F("Хранилище запомнено {0} (Киев). Если вещи туда клали или забирали без мода, зайди в хранилище один раз, чтобы обновить.",
                Kyiv.From(at.Value).ToString("dd.MM HH:mm", System.Globalization.CultureInfo.InvariantCulture));
        }

        private static void Hook()
        {
            if (_slotsGo == null) return;
            if (Time.frameCount < _builtFrame + 3) return;
            if (Time.unscaledTime < _hookAt) return;
            _hookAt = Time.unscaledTime + 0.5f;
            var content = _slotsGo.GetComponent<UserMenuCharacterSlotsPanelContent>();
            if (content == null) content = _slotsGo.GetComponentInChildren<UserMenuCharacterSlotsPanelContent>(true);
            var all = _slotsGo.GetComponentsInChildren<InteractiveIcon>(true);
            Plugin.Trace("[kit] panel: " + (content != null ? content.GetType().Name : "no component")
                         + ", cells in prefab " + (all != null ? all.Length : 0));
            if (all == null || all.Length == 0) return;

            Icons.Clear();
            if (content != null)
                try
                {
                    var known = AccessTools.Field(typeof(UserMenuCharacterSlotsPanelContent), "_slotItemRenderers")
                                          ?.GetValue(content) as IDictionary<ESlots.SlotType, InteractiveIcon>;
                    if (known != null)
                        foreach (var pair in known)
                            if (pair.Value != null) Icons[(int)pair.Key] = pair.Value;
                }
                catch (Exception e) { Plugin.Caught("[kit] game slot layout: " + e.Message); }

            if (Icons.Count == 0) ByShape();

            if (Icons.Count == 0) { Plugin.Warn("[kit] cells were not mapped to slots"); return; }

            foreach (var pair in Icons)
            {
                int slot = pair.Key;
                var icon = pair.Value;
                if (icon == null) continue;
                icon.gameObject.SetActive(true);
                icon.SetInteractable(true);
                var button = icon.GetButton();
                if (button != null)
                {
                    button.enabled = true;
                    button.interactable = true;
                    button.onClick.AddListener(() => Choose(slot));
                }
                else icon.ButtonClickEvent += ignored => Choose(slot);
                var host = button != null ? button.gameObject : icon.gameObject;
                var right = host.GetComponent<ManikinRightClick>();
                if (right == null) right = host.AddComponent<ManikinRightClick>();
                right.Act = () => Unwear(slot);
            }
            _hooked = true;
            Plugin.Trace("[kit] slots hooked up: " + Icons.Count);
            Arrange(content);
            Paint();
        }

        private static void ByShape()
        {
            var groups = new Dictionary<Transform, List<InteractiveIcon>>();
            foreach (var icon in _slotsGo.GetComponentsInChildren<InteractiveIcon>(true))
            {
                if (icon == null || icon.transform.parent == null) continue;
                List<InteractiveIcon> list;
                if (!groups.TryGetValue(icon.transform.parent, out list))
                {
                    list = new List<InteractiveIcon>();
                    groups[icon.transform.parent] = list;
                }
                list.Add(icon);
            }

            var sevens = new List<KeyValuePair<Transform, List<InteractiveIcon>>>();
            foreach (var pair in groups)
            {
                if (pair.Value.Count == 7) sevens.Add(pair);
                else if (pair.Value.Count == 4) Bind(pair.Value, WeaponOrder);
                else if (pair.Value.Count == 8) Bind(pair.Value, RelicOrder);
            }
            if (sevens.Count == 2)
            {
                sevens.Sort((a, b) => a.Key.position.x.CompareTo(b.Key.position.x));
                Bind(sevens[0].Value, LeftOrder);
                Bind(sevens[1].Value, RightOrder);
            }
            else foreach (var pair in sevens) Bind(pair.Value, LeftOrder);
        }

        private static void Bind(List<InteractiveIcon> icons, int[] order)
        {
            icons.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
            for (int i = 0; i < icons.Count && i < order.Length; i++)
                if (icons[i] != null) Icons[order[i]] = icons[i];
        }

        private static int Drawable()
        {
            int count = 0;
            foreach (var pair in Wear)
                if (pair.Value > 0 && !string.IsNullOrEmpty(Picture(pair.Value))) count++;
            return count;
        }

        private static string Picture(int thing)
        {
            string image = Flasks.ImageOf(thing);
            if (!string.IsNullOrEmpty(image)) return image;
            foreach (var pair in Storage.WornSlots())
            {
                var item = pair.Value;
                if (item == null || item.ThingId != thing || string.IsNullOrEmpty(item.Image)) continue;
                Flasks.Note(thing, item.Image, item.Subtype, item.Rarity, item.Level);
                return item.Image;
            }
            return null;
        }

        private static void Paint()
        {
            Count();
            foreach (var pair in Icons)
            {
                var icon = pair.Value;
                if (icon == null) continue;
                int thing;
                if (!Wear.TryGetValue(pair.Key, out thing) || thing <= 0)
                {
                    icon.Clear();
                    icon.SetIcon(SlotSprite(pair.Key));
                    icon.SetInteractable(true);
                    continue;
                }
                string image = Picture(thing);
                if (string.IsNullOrEmpty(image))
                {
                    Flasks.AskName(thing);
                    icon.Clear();
                    icon.SetIcon(SlotSprite(pair.Key));
                    icon.SetInteractable(true);
                    continue;
                }
                icon.Id = thing;
                icon.DisplayThing(image, (EThingSubType)Flasks.SubTypeOf(thing), (EThingRarity)Flasks.RarityOf(thing), Flasks.LevelOf(thing), 0);
                icon.SetInteractable(true);
            }
        }

        private static void Arrange(UserMenuCharacterSlotsPanelContent content)
        {
            var left = Column(content, "LeftColumnGroup");
            var right = Column(content, "RightColumnGroup");
            var relic = Column(content, "RelicGroup");
            var arms = Column(content, "WeaponGroup");

            int rows = Rows;
            if (left.Count > rows) rows = left.Count;
            if (right.Count > rows) rows = right.Count;

            float wide = Cols * Cell + (Cols - 1) * Gap;
            float high = rows * Cell + (rows - 1) * Gap;

            _gridGo = new GameObject("slots", typeof(RectTransform));
            _gridGo.transform.SetParent(_panelGo.transform, false);
            var grt = (RectTransform)_gridGo.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.sizeDelta = new Vector2(wide, high);
            grt.anchoredPosition = new Vector2(0f, -GridTop);

            if (left.Count > 0 || right.Count > 0)
            {
                for (int i = 0; i < left.Count; i++) Put(grt, left[i], 0, i);
                for (int i = 0; i < right.Count; i++) Put(grt, right[i], Cols - 1, i);
                for (int i = 0; i < relic.Count; i++) Put(grt, relic[i], 1 + i % 4, i / 4);
                for (int i = 0; i < arms.Count; i++) Put(grt, arms[i], 2 + i % 2, rows - 2 + i / 2);
            }
            else
            {
                int cell = 0;
                foreach (var pair in Icons)
                {
                    Put(grt, pair.Value, cell % Cols, cell / Cols);
                    cell++;
                }
            }

            if (_slotsGo != null) _slotsGo.SetActive(false);
        }

        private static List<InteractiveIcon> Column(UserMenuCharacterSlotsPanelContent content, string field)
        {
            var list = new List<InteractiveIcon>();
            if (content == null) return list;
            try
            {
                var group = AccessTools.Field(typeof(UserMenuCharacterSlotsPanelContent), field)?.GetValue(content) as GridLayoutGroup;
                if (group == null) return list;
                foreach (Transform child in group.transform)
                {
                    var icon = child.GetComponent<InteractiveIcon>();
                    if (icon == null) icon = child.GetComponentInChildren<InteractiveIcon>(true);
                    if (icon != null) list.Add(icon);
                }
            }
            catch (Exception e) { Plugin.Caught("[kit] group " + field + ": " + e.Message); }
            return list;
        }

        private static void Put(RectTransform grid, InteractiveIcon icon, int col, int row)
        {
            if (icon == null) return;
            var rt = icon.transform as RectTransform;
            if (rt == null) return;
            float side = rt.rect.width > 1f ? rt.rect.width : Cell;
            rt.SetParent(grid, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one * (Cell / side);
            rt.anchoredPosition = new Vector2(Cell * 0.5f + col * (Cell + Gap),
                                              -Cell * 0.5f - row * (Cell + Gap));
        }

        internal static Sprite SlotSprite(int slot)
        {
            try { return AtlasUtils.getSlotIconSprite((ESlots.SlotType)slot); }
            catch { return null; }
        }

        private static void Count()
        {
            if (_count == null) return;
            int n = 0;
            foreach (var pair in Wear) if (pair.Value > 0) n++;
            _count.text = n > 0 ? Lang.F("Вещей в наборе: {0}", n) : Lang.T("Набор пуст");
            if (_wipeText != null) _wipeText.text = n == 0 && KitCount > 1 ? Lang.T("Удалить набор") : Lang.T("Очистить");
        }

        private static void Unwear(int slot)
        {
            ManikinPicker.Close();
            int thing;
            if (!Wear.TryGetValue(slot, out thing) || thing <= 0) return;
            Wear.Remove(slot);
            Tidy(Wear);
            Keep();
            _shownSeen = -1;
            Paint();
            Plugin.Trace("[kit] " + SlotName(slot) + " emptied by right click");
        }

        private static void Choose(int slot)
        {
            int current;
            Wear.TryGetValue(slot, out current);
            ManikinPicker.Open(slot, current, thing =>
            {
                if (thing > 0) Pick(slot, thing);
                else Wear.Remove(slot);
                Tidy(Wear);
                Keep();
                _shownSeen = -1;
                Paint();
                _repaint = Time.unscaledTime + 1.5f;
            });
        }

        private static void Wipe()
        {
            if (Wear.Count == 0) { Remove(); return; }
            Wear.Clear();
            Keep();
            _shownSeen = -1;
            Paint();
            Plugin.Trace("[kit] spare kit cleared");
        }

        private static void Build()
        {
            Close();
            var go = new GameObject("QoLManikin", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo = go;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 810;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            UiScale.Own(scaler);

            var backGo = new GameObject("backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backGo.transform.SetParent(go.transform, false);
            var brt = (RectTransform)backGo.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            backGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            backGo.GetComponent<Button>().onClick.AddListener(Close);

            var shadowGo = new GameObject("shadow", typeof(RectTransform), typeof(Image));
            shadowGo.transform.SetParent(go.transform, false);
            var shrt = (RectTransform)shadowGo.transform;
            shrt.anchorMin = shrt.anchorMax = new Vector2(0.5f, 0.5f);
            shrt.sizeDelta = new Vector2(PanelW + 28f, PanelH + 28f);
            shrt.anchoredPosition = new Vector2(0f, -8f);
            var shadow = shadowGo.GetComponent<Image>();
            shadow.sprite = OnlineWindow.Rounded(16);
            shadow.type = Image.Type.Sliced;
            shadow.color = new Color(0f, 0f, 0f, 0.45f);
            shadow.raycastTarget = false;

            _panelGo = new GameObject("panel", typeof(RectTransform), typeof(Image), typeof(Outline));
            _panelGo.transform.SetParent(go.transform, false);
            var prt = (RectTransform)_panelGo.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(PanelW, PanelH);
            prt.anchoredPosition = Vector2.zero;

            var back = _panelGo.GetComponent<Image>();
            back.color = WardrobeLook.Window;
            back.sprite = OnlineWindow.Rounded(16);
            back.type = Image.Type.Sliced;
            var outline = _panelGo.GetComponent<Outline>();
            outline.effectColor = WardrobeLook.Edge;
            outline.effectDistance = new Vector2(1f, -1f);

            var title = OnlineWindow.Label(_panelGo.transform, Lang.T("Запасной набор"), 21, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(22f, -44f), new Vector2(-70f, -12f));
            title.alignment = TextAnchor.MiddleLeft;

            var sub = OnlineWindow.Label(_panelGo.transform, Lang.T("Во что переодеться, когда вещи сданы"), 12, FontStyle.Normal, WardrobeLook.Faint);
            OnlineWindow.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(22f, -64f), new Vector2(-70f, -44f));
            sub.alignment = TextAnchor.MiddleLeft;

            Strip(_panelGo.transform, -74f, 22f, 22f, WardrobeLook.Edge, 1f);
            Tabs();

            OnlineWindow.MakeCloseButton(_panelGo.transform, Close);

            float wide = Cols * Cell + (Cols - 1) * Gap;
            float high = Rows * Cell + (Rows - 1) * Gap;
            var stageGo = new GameObject("stage", typeof(RectTransform), typeof(Image), typeof(Outline));
            stageGo.transform.SetParent(_panelGo.transform, false);
            var strt = (RectTransform)stageGo.transform;
            strt.anchorMin = strt.anchorMax = new Vector2(0.5f, 1f);
            strt.pivot = new Vector2(0.5f, 1f);
            strt.sizeDelta = new Vector2(wide + 28f, high + 28f);
            strt.anchoredPosition = new Vector2(0f, -GridTop + 14f);
            var stage = stageGo.GetComponent<Image>();
            stage.sprite = OnlineWindow.Rounded(10);
            stage.type = Image.Type.Sliced;
            stage.color = WardrobeLook.Field;
            stage.raycastTarget = false;
            var stageEdge = stageGo.GetComponent<Outline>();
            stageEdge.effectColor = new Color(1f, 1f, 1f, 0.05f);
            stageEdge.effectDistance = new Vector2(1f, -1f);

            float mid = -GridTop - 3.5f * Cell - 3f * Gap;
            _count = OnlineWindow.Label(_panelGo.transform, "", 13, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place(_count.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-110f, mid + 26f), new Vector2(110f, mid + 50f));
            _count.raycastTarget = false;

            var wipe = OnlineWindow.MakeGameButton(_panelGo.transform, Lang.T("Очистить"), 150f, 36f, Wipe);
            OnlineWindow.Place((RectTransform)wipe.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(-75f, mid - 18f), new Vector2(75f, mid + 18f));
            _wipeText = wipe.GetComponentInChildren<Text>();
            Count();

            var prefab = VisualPrefabsHolder.Instance != null ? VisualPrefabsHolder.Instance.UserMenuCharacterSlotsPanelContentPrefab : null;
            if (prefab == null) throw new Exception("game equipment window not found");
            _slotsGo = UnityEngine.Object.Instantiate(prefab, _panelGo.transform, false);
            _slotsGo.name = "QoLSlots";
            _builtFrame = Time.frameCount;
            var hide = _slotsGo.GetComponent<CanvasGroup>();
            if (hide == null) hide = _slotsGo.AddComponent<CanvasGroup>();
            hide.alpha = 0f;
            var srt = _slotsGo.transform as RectTransform;
            if (srt != null)
            {
                srt.anchorMin = Vector2.zero;
                srt.anchorMax = Vector2.one;
                srt.offsetMin = Vector2.zero;
                srt.offsetMax = Vector2.zero;
                srt.localScale = Vector3.one;
            }

            float foot = -GridTop - high - 14f - 12f;
            Strip(_panelGo.transform, foot, 22f, 22f, WardrobeLook.Edge, 1f);
            _status = OnlineWindow.Label(_panelGo.transform, Note(), 12, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place(_status.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(22f, 12f), new Vector2(-22f, foot - 10f));
            _status.alignment = TextAnchor.UpperLeft;
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;
            _status.supportRichText = true;
            _status.lineSpacing = 1.15f;
        }

        private static void Strip(Transform host, float y, float left, float right, Color color, float thick)
        {
            var go = new GameObject("line", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(host, false);
            OnlineWindow.Place((RectTransform)go.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(left, y - thick), new Vector2(-right, y));
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }
    }

    internal sealed class ManikinRightClick : MonoBehaviour, IPointerClickHandler
    {
        internal Action Act;

        public void OnPointerClick(PointerEventData e)
        {
            if (e == null || e.button != PointerEventData.InputButton.Right) return;
            try { if (Act != null) Act(); }
            catch (Exception ex) { Plugin.Caught("[kit] right click: " + ex.Message); }
        }
    }
}
