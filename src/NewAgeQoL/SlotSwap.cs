using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Thingtabs;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class SlotSwap
    {
        private static readonly ESlots.SlotType[] MainWeapons =
        {
            ESlots.SlotType.RIGHTHANDSLOT,
            ESlots.SlotType.LEFTHANDSLOT,
        };

        private static readonly ESlots.SlotType[] SpareWeapons =
        {
            ESlots.SlotType.ADDITIONALRIGHTHANDSLOT,
            ESlots.SlotType.ADDITIONALLEFTHANDSLOT,
        };

        private static readonly ESlots.SlotType[] MainRelics =
        {
            ESlots.SlotType.RELICSLOT1,
            ESlots.SlotType.RELICSLOT2,
            ESlots.SlotType.RELICSLOT3,
            ESlots.SlotType.RELICSLOT4,
        };

        private static readonly ESlots.SlotType[] SpareRelics =
        {
            ESlots.SlotType.ADDITIONALRELICSLOT1,
            ESlots.SlotType.ADDITIONALRELICSLOT2,
            ESlots.SlotType.ADDITIONALRELICSLOT3,
            ESlots.SlotType.ADDITIONALRELICSLOT4,
        };

        private static readonly Dictionary<ESlots.SlotType, Piece> Held = new Dictionary<ESlots.SlotType, Piece>();
        private static readonly Dictionary<int, int> TabOfKind = new Dictionary<int, int>();

        private static readonly AccessTools.FieldRef<UserMenuCharacterSlotsPanelContent, Button> WeaponToggle =
            AccessTools.FieldRefAccess<UserMenuCharacterSlotsPanelContent, Button>("BtnAdditionalWeaponSlots");

        private static readonly AccessTools.FieldRef<UserMenuCharacterSlotsPanelContent, Button> RelicToggle =
            AccessTools.FieldRefAccess<UserMenuCharacterSlotsPanelContent, Button>("BtnAdditionalReliquaieSlots");

        private static readonly AccessTools.FieldRef<UserMenuCharacterSlotsPanelContent,
                                                     IDictionary<ESlots.SlotType, InteractiveIcon>> SlotIcons =
            AccessTools.FieldRefAccess<UserMenuCharacterSlotsPanelContent,
                                       IDictionary<ESlots.SlotType, InteractiveIcon>>("_slotItemRenderers");

        private static readonly AccessTools.FieldRef<UserMenuCharacterSlotsPanelContent, GridLayoutGroup> LeftColumn =
            AccessTools.FieldRefAccess<UserMenuCharacterSlotsPanelContent, GridLayoutGroup>("LeftColumnGroup");

        private static readonly AccessTools.FieldRef<UserMenuCharacterSlotsPanelContent, GridLayoutGroup> RightColumn =
            AccessTools.FieldRefAccess<UserMenuCharacterSlotsPanelContent, GridLayoutGroup>("RightColumnGroup");

        private static readonly Dictionary<int, Vector2> Home = new Dictionary<int, Vector2>();
        private const float Gap = 8f;

        private static readonly AccessTools.FieldRef<UserMenuCharacterSlotsPanelContent, GridLayoutGroup> RelicRow =
            AccessTools.FieldRefAccess<UserMenuCharacterSlotsPanelContent, GridLayoutGroup>("RelicGroup");

        private static readonly AccessTools.FieldRef<InteractiveIcon, Image> IconOf =
            AccessTools.FieldRefAccess<InteractiveIcon, Image>("IconImage");

        private static readonly AccessTools.FieldRef<InteractiveIcon, Image> FrameOf =
            AccessTools.FieldRefAccess<InteractiveIcon, Image>("FrameImage");

        private static readonly AccessTools.FieldRef<InteractiveIcon, Text> CounterOf =
            AccessTools.FieldRefAccess<InteractiveIcon, Text>("CounterText");

        private static readonly AccessTools.FieldRef<UserMenuCharacterSlotsPanelContent, GridLayoutGroup> WeaponRow =
            AccessTools.FieldRefAccess<UserMenuCharacterSlotsPanelContent, GridLayoutGroup>("WeaponGroup");

        private static UserMenuCharacterSlotsPanelContent _panel;
        private static string _told;
        private static Sprite _cycle, _shirt;
        private static float _nextArrange;
        private static Button _weapons, _relics, _kit;
        private static Text _note;
        private static float _noteUntil;
        private static bool _busy;
        private static float _owedAt;
        private static int _owedTries;

        internal static bool Busy => _busy || Waiting.Count > 0 || Owed.Count > 0;

        private static bool Fighting()
        {
            try
            {
                bool fight = SideButtons.InCombat() || (Controllers.User != null && Controllers.User.InCombat);
                if (!fight) return false;
                var cd = FighterHint.Cd();
                return cd == null || cd.RoundType != RoundType.WALK_ROUND;
            }
            catch { return false; }
        }

        internal static void Sync(UserMenuCharacterSlotsPanelContent panel,
                                  IDictionary<ESlots.SlotType, InventoryWearResponseMessageItem> worn)
        {
            try
            {
                Held.Clear();
                if (worn != null)
                    foreach (var pair in worn)
                    {
                        if (pair.Value == null) continue;
                        Held[pair.Key] = new Piece
                        {
                            Id = pair.Value.InventoryId,
                            ThingId = pair.Value.ThingId,
                            Kind = pair.Value.Subtype,
                        };
                    }

                var face = Slot(panel, ESlots.SlotType.RELICSLOT1);
                if (_weapons == null)
                    _weapons = Build(WeaponToggle(panel), face, "QoLSwapWeapons",
                                     () => Swap("оружие", MainWeapons, SpareWeapons));
                if (_relics == null)
                    _relics = Build(RelicToggle(panel), face, "QoLSwapRelics",
                                    () => Swap("реликвии", MainRelics, SpareRelics));
                if (_kit == null)
                    _kit = Build(RelicToggle(panel), face, "QoLKitOpen", Manikin.Toggle, Shirt());

                _panel = panel;
                Arrange(panel);

                Show(_weapons, true);
                Show(_relics, true);
                Allow(_weapons, Any(MainWeapons) || Any(SpareWeapons));
                Allow(_relics, Any(MainRelics) || Any(SpareRelics));
                Show(_kit, true);
            }
            catch (System.Exception e) { Plugin.Fault("[slots] gear window: " + e.Message); }
        }

        internal static void LearnTabs(ThingTabInventoryResponseMessage content)
        {
            try
            {
                if (content?.Things == null || content.TabNumber <= 0) return;
                if (content.TabNumber == 18) return;
                foreach (var thing in content.Things)
                    if (thing != null) TabOfKind[thing.SubType] = content.TabNumber;
            }
            catch (System.Exception slip) { Plugin.Slip("[SlotSwap]", slip); }
        }

        internal static void Tick()
        {
            if (_panel != null && _panel.gameObject.activeInHierarchy && Time.unscaledTime >= _nextArrange)
            {
                _nextArrange = Time.unscaledTime + 0.25f;
                try { Arrange(_panel); }
                catch (System.Exception e) { Plugin.Fault("[slots] layout: " + e.Message); _panel = null; }
            }
            if (Owed.Count > 0 && !_busy && Plugin.Instance != null && Time.unscaledTime >= _owedAt && !Fighting() && SideButtons.InWorld())
                Plugin.Instance.StartCoroutine(Redress());
            if (_note == null || !_note.gameObject.activeSelf) return;
            if (Time.unscaledTime > _noteUntil) _note.gameObject.SetActive(false);
        }

        private static bool Any(ESlots.SlotType[] slots)
        {
            foreach (var slot in slots)
                if (Held.TryGetValue(slot, out var piece) && piece != null && piece.Id > 0) return true;
            return false;
        }

        private static void Show(Button button, bool on)
        {
            if (button != null && button.gameObject.activeSelf != on) button.gameObject.SetActive(on);
        }

        private static void Allow(Button button, bool on)
        {
            if (button == null) return;
            if (button.interactable != on) button.interactable = on;
            var mark = button.transform.Find("arrows");
            var art = mark != null ? mark.GetComponent<Image>() : null;
            if (art == null) return;
            var tint = on ? WardrobeLook.Accent : new Color(0.45f, 0.45f, 0.45f, 0.6f);
            if (art.color != tint) art.color = tint;
        }

        private sealed class Piece
        {
            internal int Id;
            internal int ThingId;
            internal int Kind;
        }

        private sealed class Job
        {
            internal string What;
            internal ESlots.SlotType[] Main;
            internal ESlots.SlotType[] Spare;
        }

        private sealed class Debt
        {
            internal Piece Piece;
            internal EThingActionButton Action;
        }

        private static readonly List<Job> Waiting = new List<Job>();
        private static readonly List<Debt> Owed = new List<Debt>();

        private static void Swap(string what, ESlots.SlotType[] main, ESlots.SlotType[] spare)
        {
            if (Plugin.Instance == null) return;
            if (Fighting())
            {
                Note(Lang.T("в фазе боя менять нельзя"), 3f);
                return;
            }
            if (Owed.Count > 0)
            {
                Note(Lang.T("сначала надеваю снятое"), 3f);
                return;
            }
            if (!_busy)
            {
                Plugin.Instance.StartCoroutine(Run(what, main, spare));
                return;
            }
            foreach (var job in Waiting) if (job.What == what) return;
            if (Waiting.Count >= 2) return;
            Waiting.Add(new Job { What = what, Main = main, Spare = spare });
            Note(Lang.F("{0}: в очереди", Lang.T(what)), 6f);
        }

        private static void Next()
        {
            if (Waiting.Count == 0 || Plugin.Instance == null) return;
            var job = Waiting[0];
            Waiting.RemoveAt(0);
            Plugin.Instance.StartCoroutine(Run(job.What, job.Main, job.Spare));
        }

        private static IEnumerator Run(string what, ESlots.SlotType[] main, ESlots.SlotType[] spare)
        {
            _busy = true;
            try
            {
                if (Fighting() || Owed.Count > 0)
                {
                    Waiting.Clear();
                    Note(Lang.T("в фазе боя менять нельзя"), 3f);
                    yield break;
                }
                var dressed = Pieces(main);
                var stash = Pieces(spare);
                if (dressed.Count == 0 && stash.Count == 0)
                {
                    Note(Lang.T("менять нечего"), 2f);
                    yield break;
                }

                Note(Lang.F("меняю {0}…", Lang.T(what)), 6f);
                Plugin.Trace("[slots] swapping " + what + ": worn " + dressed.Count + ", spare " + stash.Count);
                _failed = null;

                var off = new List<Piece>();
                foreach (var piece in dressed) { if (_failed != null) break; yield return Strip(piece); if (_failed == null) off.Add(piece); }
                foreach (var piece in stash) { if (_failed != null) break; yield return Strip(piece); if (_failed == null) off.Add(piece); }

                bool swapped = _failed == null;
                var plan = new List<Debt>();
                foreach (var piece in stash)
                    if (off.Contains(piece)) plan.Add(new Debt { Piece = piece, Action = swapped ? EThingActionButton.DRESS : EThingActionButton.DRESS_ADDITIONAL_SLOT });
                foreach (var piece in dressed)
                    if (off.Contains(piece)) plan.Add(new Debt { Piece = piece, Action = swapped ? EThingActionButton.DRESS_ADDITIONAL_SLOT : EThingActionButton.DRESS });

                string failed = _failed;
                _failed = null;
                foreach (var debt in plan)
                {
                    if (_failed == null) yield return Act(debt.Piece, debt.Action);
                    if (_failed != null) Owed.Add(debt);
                }
                if (failed == null) failed = _failed;

                try { NetworkConnection.Instance?.SendRequest(new InventoryWearRequest()); }
                catch (System.Exception slip) { Plugin.Slip("[SlotSwap]", slip); }
                if (Owed.Count > 0)
                {
                    _owedAt = Time.unscaledTime + 2f;
                    _owedTries = 0;
                    Plugin.Warn("[slots] swap of " + what + " broke (" + failed + "), " + Owed.Count + " items left in the bag, will dress them after the fight");
                    Waiting.Clear();
                    Note(Lang.F("{0}: не удалось — {1}. В сумке {2} шт., надену после боя", Lang.T(what), failed, Owed.Count), 8f);
                }
                else if (failed != null) Note(Lang.F("{0}: не удалось — {1}", Lang.T(what), failed), 6f);
                else Note(Lang.F("{0}: готово", Lang.T(what)), 3f);
            }
            finally { _busy = false; Next(); }
        }

        private static IEnumerator Redress()
        {
            _busy = true;
            try
            {
                _owedTries++;
                var debts = new List<Debt>(Owed);
                Owed.Clear();
                Plugin.Trace("[slots] dressing back after the fight: " + debts.Count + " items, attempt " + _owedTries);
                _failed = null;
                foreach (var debt in debts)
                {
                    if (_failed == null && !Fighting()) yield return Act(debt.Piece, debt.Action);
                    if (_failed != null || Fighting()) Owed.Add(debt);
                }
                try { NetworkConnection.Instance?.SendRequest(new InventoryWearRequest()); }
                catch (System.Exception slip) { Plugin.Slip("[SlotSwap]", slip); }
                if (Owed.Count == 0) Note(Lang.T("снятое надето обратно"), 4f);
                else if (_owedTries >= 3)
                {
                    Plugin.Warn("[slots] could not dress back " + Owed.Count + " items: " + _failed);
                    Note(Lang.F("не удалось надеть обратно {0} шт. — {1}", Owed.Count, _failed ?? Lang.T("бой")), 8f);
                    Owed.Clear();
                }
                else _owedAt = Time.unscaledTime + 3f;
            }
            finally { _busy = false; Next(); }
        }

        private static IEnumerator Strip(Piece piece)
        {
            yield return Act(piece, EThingActionButton.TAKE_OFF);
        }

        private static List<Piece> Pieces(ESlots.SlotType[] slots)
        {
            var list = new List<Piece>();
            foreach (var slot in slots)
                if (Held.TryGetValue(slot, out var piece) && piece != null && piece.Id > 0)
                    list.Add(new Piece { Id = piece.Id, ThingId = piece.ThingId, Kind = piece.Kind });
            return list;
        }

        private static void Apply(Piece piece)
        {
            var reply = _reply;
            _reply = null;
            if (reply == null) return;

            if (!reply.Success)
            {
                Plugin.Warn("[slots] server refused: " + reply.ErrorMessage);
                _failed = Said(reply.ErrorMessage);
                return;
            }

            foreach (var change in reply.ChangesInSlots)
            {
                if (change == null) continue;
                var slot = (ESlots.SlotType)change.SlotId;
                if (change.IsDressed && change.InventoryId.HasValue)
                {
                    Held[slot] = new Piece
                    {
                        Id = change.InventoryId.Value,
                        ThingId = change.ThingId ?? 0,
                        Kind = change.SubType ?? 0,
                    };
                    if (piece != null && change.ThingId == piece.ThingId) piece.Id = change.InventoryId.Value;
                    Plugin.Trace("[slots] slot " + slot + " ← item " + change.InventoryId);
                }
                else if (!change.IsDressed)
                {
                    Held.Remove(slot);
                    Plugin.Trace("[slots] slot " + slot + " emptied");
                }
            }

            foreach (var change in reply.ChangesInTab)
            {
                if (change == null) continue;
                if (piece != null && change.ThingId == piece.ThingId)
                {
                    piece.Id = change.Id;
                    piece.Kind = change.SubType;
                    Plugin.Trace("[slots] item " + change.ThingId + " in bag with id " + change.Id);
                }
            }
        }

        private static IEnumerator Act(Piece piece, EThingActionButton action)
        {
            Listen();
            foreach (int tab in Tabs(piece))
            {
                _reply = null;
                _waitFor = piece.Id;
                if (!Send(piece.Id, action, tab))
                {
                    if (_failed == null) _failed = Lang.T("запрос не ушёл на сервер");
                    yield break;
                }

                float t = 0f;
                while (_reply == null && t < 0.8f) { yield return null; t += Time.unscaledDeltaTime; }
                if (_reply != null) { Apply(piece); yield break; }
                Plugin.Trace("[slots] no reply to " + action + " of item " + piece.Id + " in tab " + tab);
            }
            Plugin.Warn("[slots] server rejected " + action + ": item " + piece.Id
                                   + " (thing " + piece.ThingId + ", subtype " + piece.Kind + ")");
            if (_failed == null) _failed = Lang.T("сервер не ответил");
        }

        private static IEnumerable<int> Tabs(Piece piece)
        {
            if (piece.Kind > 0 && TabOfKind.TryGetValue(piece.Kind, out int tab)) yield return tab;
            yield return 0;
            yield return 18;
        }

        private static ThingContextActionResponseMessage _reply;
        private static string _failed;

        private static string Said(string key)
        {
            if (string.IsNullOrEmpty(key)) return Lang.T("сервер отказал");
            try
            {
                string text = ResourceStrings.GetString(key);
                if (!string.IsNullOrEmpty(text) && text != key) return text;
            }
            catch (System.Exception slip) { Plugin.Slip("[SlotSwap]", slip); }
            return key;
        }
        private static int _waitFor;
        private static bool _listening;

        private static void Listen()
        {
            if (_listening) return;
            try
            {
                var conn = NetworkConnection.Instance;
                if (conn == null || !conn.IsConnected()) return;
                conn.AddMessageListener(ResponseConsts.THING_CONTEXT_ACTION_RESPONSE, msg =>
                {
                    var reply = msg as ThingContextActionResponseMessage;
                    if (reply != null && reply.Id == _waitFor) _reply = reply;
                });
                _listening = true;
            }
            catch (System.Exception e) { Plugin.Fault("[slots] reply listener: " + e.Message); }
        }

        private static bool Send(int inventoryId, EThingActionButton action, int tab)
        {
            try
            {
                var conn = NetworkConnection.Instance;
                if (conn == null || !conn.IsConnected()) { Note(Lang.T("нет соединения"), 3f); return false; }
                conn.SendRequest(new ContextActionRequest(inventoryId, (int)action,
                                                          (int)EThingContextWindow.WINDOW_INVENTORY, tab, null));
                Plugin.Trace("[slots] " + action + " item " + inventoryId + " tab " + tab);
                return true;
            }
            catch (System.Exception e)
            {
                Plugin.Fault("[slots] send: " + e.Message);
                Note(Lang.F("не вышло: {0}", e.Message), 4f);
                return false;
            }
        }

        private static void Note(string text, float seconds)
        {
            try
            {
                var host = _weapons != null ? _weapons.transform.parent as RectTransform : null;
                if (host == null) return;

                if (_note == null)
                {
                    var go = new GameObject("QoLSwapNote", typeof(RectTransform), typeof(Text), typeof(Outline));
                    go.transform.SetParent(host, worldPositionStays: false);
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0f);
                    rt.sizeDelta = new Vector2(360f, 30f);

                    _note = go.GetComponent<Text>();
                    _note.font = SideButtons.GameFont();
                    _note.fontSize = 20;
                    _note.fontStyle = FontStyle.Bold;
                    _note.alignment = TextAnchor.MiddleCenter;
                    _note.color = new Color(1f, 0.93f, 0.6f);
                    _note.raycastTarget = false;
                    _note.horizontalOverflow = HorizontalWrapMode.Wrap;
                    _note.verticalOverflow = VerticalWrapMode.Truncate;
                    _note.resizeTextForBestFit = true;
                    _note.resizeTextMinSize = 13;
                    _note.resizeTextMaxSize = 20;

                    var outline = go.GetComponent<Outline>();
                    outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                    outline.effectDistance = new Vector2(1.5f, -1.5f);
                }

                var nrt = (RectTransform)_note.transform;
                nrt.sizeDelta = new Vector2(Mathf.Max(200f, host.rect.width - 24f), 56f);
                nrt.anchoredPosition = new Vector2(0f, host.rect.height * 0.24f);
                nrt.SetAsLastSibling();
                _note.text = text;
                _note.gameObject.SetActive(true);
                _noteUntil = Time.unscaledTime + seconds;
            }
            catch (System.Exception slip) { Plugin.Slip("[SlotSwap]", slip); }
        }

        private static Button Build(Button sample, RectTransform face, string name, UnityEngine.Events.UnityAction click,
                                    Sprite sign = null)
        {
            if (sample == null || face == null) return null;
            var host = sample.transform.parent as RectTransform;
            var source = face.GetComponent<InteractiveIcon>();
            if (host == null || source == null) return null;

            var hide = new List<string>
            {
                Path(face, IconOf(source) != null ? IconOf(source).transform : null),
                Path(face, FrameOf(source) != null ? FrameOf(source).transform : null),
                Path(face, CounterOf(source) != null ? CounterOf(source).transform : null),
            };

            var go = Object.Instantiate(face.gameObject, host, false);
            go.name = name;
            Clones.StripHotkeys(go, face.gameObject);
            foreach (var part in go.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (part == null || part is Graphic || part is Mask || part is RectMask2D || part is BaseMeshEffect) continue;
                try { Object.DestroyImmediate(part); }
                catch (System.Exception slip) { Plugin.Slip("[SlotSwap]", slip); }
            }
            foreach (var path in hide)
            {
                if (path == null) continue;
                var t = path.Length == 0 ? go.transform : go.transform.Find(path);
                if (t == null) continue;
                if (t == go.transform) { var im = t.GetComponent<Image>(); if (im != null) im.enabled = false; }
                else t.gameObject.SetActive(false);
            }

            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.localScale = Vector3.one;
            rt.SetAsLastSibling();

            var root = go.GetComponent<Image>();
            if (root != null) { root.raycastTarget = true; root.color = Color.white; }

            var mark = new GameObject("arrows", typeof(RectTransform), typeof(Image));
            mark.transform.SetParent(go.transform, false);
            var box = (RectTransform)mark.transform;
            box.anchorMin = new Vector2(0.22f, 0.22f);
            box.anchorMax = new Vector2(0.78f, 0.78f);
            box.offsetMin = box.offsetMax = Vector2.zero;
            var art = mark.GetComponent<Image>();
            art.sprite = sign != null ? sign : Cycle();
            art.color = WardrobeLook.Accent;
            art.preserveAspect = true;
            art.raycastTarget = false;

            var button = go.AddComponent<Button>();
            button.targetGraphic = root != null ? (Graphic)root : art;
            button.interactable = true;
            button.onClick.AddListener(() =>
            {
                Plugin.Trace("[slots] button pressed " + name);
                click();
            });
            go.SetActive(true);
            return button;
        }

        private static string Path(Transform root, Transform t)
        {
            if (t == null) return null;
            var parts = new List<string>();
            while (t != null && t != root) { parts.Insert(0, t.name); t = t.parent; }
            return t == root ? string.Join("/", parts.ToArray()) : null;
        }

        private static Sprite Cycle()
        {
            if (_cycle == null || _cycle.texture == null) _cycle = Paint("slots_cycle", Arrows);
            return _cycle;
        }

        private static readonly Vector2[] Coat =
        {
            new Vector2(47f, 108f), new Vector2(18f, 90f), new Vector2(8f, 70f), new Vector2(26f, 58f),
            new Vector2(36f, 72f), new Vector2(36f, 20f), new Vector2(92f, 20f), new Vector2(92f, 72f),
            new Vector2(102f, 58f), new Vector2(120f, 70f), new Vector2(110f, 90f), new Vector2(81f, 108f),
            new Vector2(74f, 96f), new Vector2(64f, 91f), new Vector2(54f, 96f),
        };

        private static Sprite Shirt()
        {
            if (_shirt == null || _shirt.texture == null) _shirt = Paint("slots_shirt", Clothed);
            return _shirt;
        }

        private static bool Clothed(float x, float y)
        {
            bool hit = false;
            for (int i = 0, j = Coat.Length - 1; i < Coat.Length; j = i++)
            {
                var a = Coat[i];
                var b = Coat[j];
                if ((a.y > y) == (b.y > y)) continue;
                if (x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) hit = !hit;
            }
            return hit;
        }

        private static Sprite Paint(string key, System.Func<float, float, bool> inside)
        {
            const int size = 128;
            var tex = Baked.Get(key, Baked.Build, () => Draw(size, inside));
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sprite;
        }

        private static Texture2D Draw(int size, System.Func<float, float, bool> inside)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                            if (inside(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f)) hit++;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 16));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private static readonly Vector2[] HeadA = Tip(40f), HeadB = Tip(220f);

        private static Vector2[] Tip(float end)
        {
            float e = end * Mathf.Deg2Rad, t = (end - 34f) * Mathf.Deg2Rad;
            return new[]
            {
                new Vector2(64f + 26f * Mathf.Cos(e), 64f + 26f * Mathf.Sin(e)),
                new Vector2(64f + 58f * Mathf.Cos(e), 64f + 58f * Mathf.Sin(e)),
                new Vector2(64f + 42f * Mathf.Cos(t), 64f + 42f * Mathf.Sin(t)),
            };
        }

        private static bool Arrows(float x, float y)
        {
            float dx = x - 64f, dy = y - 64f;
            float rr = dx * dx + dy * dy;
            if (rr >= 36f * 36f && rr <= 48f * 48f)
            {
                float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (a < 0f) a += 360f;
                if ((a >= 40f && a <= 170f) || (a >= 220f && a <= 350f)) return true;
            }
            return Head(x, y, HeadA) || Head(x, y, HeadB);
        }

        private static bool Head(float x, float y, Vector2[] tri)
        {
            var p = new Vector2(x, y);
            float d1 = Cross(p, tri[0], tri[1]), d2 = Cross(p, tri[1], tri[2]), d3 = Cross(p, tri[2], tri[0]);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        private static float Cross(Vector2 p, Vector2 a, Vector2 b)
        {
            return (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
        }

        private static RectTransform Slot(UserMenuCharacterSlotsPanelContent panel, ESlots.SlotType slot)
        {
            var icons = SlotIcons(panel);
            if (icons == null || !icons.TryGetValue(slot, out var icon) || icon == null) return null;
            return icon.transform as RectTransform;
        }

        private struct Plan
        {
            internal float Side, Spread, Lift, Drop, Shove;
            internal Vector2 Relics, Weapons, Kit;
            internal bool Fits;
        }

        private static void Arrange(UserMenuCharacterSlotsPanelContent panel)
        {
            var relic = Slot(panel, ESlots.SlotType.RELICSLOT1);
            var hand = Slot(panel, ESlots.SlotType.RIGHTHANDSLOT);
            var top = Slot(panel, ESlots.SlotType.HELMETSLOT);
            var low = Slot(panel, ESlots.SlotType.RINGSLOT2);
            var far = Slot(panel, ESlots.SlotType.NECKLACESLOT);
            var left = Group(LeftColumn(panel));
            var right = Group(RightColumn(panel));
            var row = Group(RelicRow(panel));
            var arms = Group(WeaponRow(panel));
            var toggle = RelicToggle(panel) != null ? (RectTransform)RelicToggle(panel).transform : null;
            var lever = WeaponToggle(panel) != null ? (RectTransform)WeaponToggle(panel).transform : null;
            var host = left != null ? left.parent as RectTransform : null;
            if (host == null || relic == null || hand == null || top == null || low == null || far == null
                || right == null || row == null || arms == null) return;
            if (relic.rect.width < 1f || hand.rect.width < 1f || top.rect.width < 1f) return;

            var groups = new[] { left, right, row, arms };
            float even = hand.rect.height > 1f ? relic.rect.height / hand.rect.height : 1f;
            var plan = default(Plan);
            float k = 0.92f;
            for (; ; k -= 0.02f)
            {
                foreach (var g in groups)
                {
                    Restore(g);
                    float z = g == arms ? k * even : k;
                    g.localScale = new Vector3(z, z, 1f);
                }
                if (toggle != null) Restore(toggle);
                if (lever != null) Restore(lever);
                plan = Measure(panel, host, relic, hand, top, low, far);
                if (plan.Fits || k <= 0.7f) break;
            }

            Shift(host, left, new Vector2(-plan.Spread, -plan.Drop));
            Shift(host, right, new Vector2(plan.Spread, -plan.Drop));
            Shift(host, row, new Vector2(0f, plan.Lift));
            if (toggle != null) Shift(host, toggle, new Vector2(0f, plan.Lift));
            Shift(host, arms, new Vector2(plan.Shove, 0f));
            if (lever != null) Shift(host, lever, new Vector2(plan.Shove, 0f));

            Put(host, _relics, plan.Relics, plan.Side);
            Put(host, _weapons, plan.Weapons, plan.Side);
            Put(host, _kit, plan.Kit, plan.Side);

            string told = "scale " + k.ToString("0.00") + ", side " + plan.Side.ToString("0") + ", lift " + plan.Lift.ToString("0")
                        + ", drop " + plan.Drop.ToString("0") + ", spread " + plan.Spread.ToString("0") + (plan.Fits ? "" : ", does not fit");
            if (told != _told) { _told = told; Plugin.Trace("[slots] gear layout: " + told); }
        }

        private static Plan Measure(UserMenuCharacterSlotsPanelContent panel, RectTransform host, RectTransform relic,
                                    RectTransform hand, RectTransform top, RectTransform low, RectTransform far)
        {
            var relicBox = Box(host, relic);
            var other = Slot(panel, ESlots.SlotType.LEFTHANDSLOT);
            var handBox = other != null && other.gameObject.activeInHierarchy
                ? Union(Box(host, hand), Box(host, other)) : Box(host, hand);
            var cell = Box(host, top);
            var bottom = Box(host, low);
            var edge = Box(host, far);
            var area = host.rect;

            var plan = new Plan { Side = relicBox.height };
            plan.Shove = (plan.Side + Gap) * 0.5f;
            plan.Spread = Mathf.Max(0f, cell.xMax - (handBox.xMin + plan.Shove - Gap - plan.Side - Gap));
            plan.Spread = Mathf.Max(plan.Spread, handBox.xMax + plan.Shove + Gap - edge.xMin);
            float need = Mathf.Max(0f, cell.yMax - (relicBox.yMin - Gap * 0.5f));
            float below = Mathf.Max(0f, bottom.yMin - area.yMin);
            float above = Mathf.Max(0f, area.yMax - relicBox.yMax);
            plan.Lift = need <= below ? 0f : Mathf.Min(need - below, above);
            plan.Drop = need - plan.Lift;
            plan.Fits = plan.Drop <= below + 0.5f
                     && cell.xMin - plan.Spread >= area.xMin - 0.5f
                     && edge.xMax + plan.Spread <= area.xMax + 0.5f;
            plan.Relics = new Vector2(cell.center.x - plan.Spread, relicBox.center.y + plan.Lift);
            plan.Kit = new Vector2(edge.center.x + plan.Spread, plan.Relics.y);
            plan.Weapons = new Vector2(handBox.xMin + plan.Shove - Gap - plan.Side * 0.5f, handBox.center.y);
            return plan;
        }

        private static RectTransform Group(GridLayoutGroup group)
        {
            return group != null ? (RectTransform)group.transform : null;
        }

        private static void Restore(RectTransform rt)
        {
            int key = rt.GetInstanceID();
            if (Home.TryGetValue(key, out var at)) rt.anchoredPosition = at;
            else Home[key] = rt.anchoredPosition;
        }

        private static void Shift(RectTransform host, RectTransform rt, Vector2 by)
        {
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            Vector2 local = parent.InverseTransformVector(host.TransformVector(by));
            rt.anchoredPosition = Home[rt.GetInstanceID()] + local;
        }

        private static void Put(RectTransform host, Button button, Vector2 center, float side)
        {
            if (button == null) return;
            var rt = (RectTransform)button.transform;
            var parent = rt.parent as RectTransform;
            if (parent == null || rt.rect.width < 1f) return;
            float wide = parent.InverseTransformVector(host.TransformVector(new Vector3(side, 0f, 0f))).magnitude;
            float k = wide / rt.rect.width;
            rt.localScale = new Vector3(k, k, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Vector3 at = parent.InverseTransformPoint(host.TransformPoint(center));
            rt.localPosition = new Vector3(at.x, at.y, rt.localPosition.z);
        }

        private static Rect Box(RectTransform host, RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 a = host.InverseTransformPoint(corners[0]);
            Vector2 b = host.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Rect Union(Rect a, Rect b)
        {
            return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
        }
    }

    [HarmonyPatch(typeof(UserMenuCharacterSlotsPanelContent), "UpdateView")]
    public static class SlotSwapViewPatch
    {
        private static void Postfix(UserMenuCharacterSlotsPanelContent __instance,
                                    IDictionary<ESlots.SlotType, InventoryWearResponseMessageItem> wearedSlots)
        {
            if (__instance == null || Manikin.Owns(__instance.transform)) return;
            SlotSwap.Sync(__instance, wearedSlots);
        }
    }
}
