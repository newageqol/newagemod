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
        private static void Tip(int slot)
        {
            Untip();
            RectTransform cell;
            if (_panelGo == null || !Cells.TryGetValue(slot, out cell) || cell == null) return;
            WardrobeThing thing;
            string raw;
            string title, about;
            List<WardrobePicker.TipBlock> sections = null;
            Color color;
            if (S.Worn.TryGetValue(slot, out thing) && thing != null)
            {
                title = Lang.Game(thing.Name);
                color = WardrobeData.RarityColor(thing.Rarity);
                var head = new StringBuilder(Lang.T("ур. ")).Append(thing.Level);
                string rarity = WardrobeData.RarityName(thing.Rarity);
                if (rarity.Length > 0) head.Append(" · ").Append(rarity);
                if (!S.Fits(thing))
                {
                    var add = new int[7];
                    S.Missing(thing, add);
                    head.Append(Lang.T(" · не действует: не хватает ")).Append(Gaps(add));
                }
                about = head.ToString();
                sections = WardrobePicker.Sections(thing);
            }
            else if (S.Unknown.TryGetValue(slot, out raw))
            {
                title = Lang.Game(WardrobeState.Title(raw));
                color = WardrobeLook.Label;
                about = Lang.T("Этой вещи нет в базе, в расчёт она не идёт");
            }
            else
            {
                title = WardrobeData.SlotName(slot);
                color = WardrobeLook.Bright;
                about = Lang.T("Пусто — щёлкни, чтобы выбрать вещь");
            }

            const float Width = 300f;
            _tipGo = new GameObject("QoLWardrobeTip", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            _tipGo.transform.SetParent(_panelGo.transform, false);
            var rt = (RectTransform)_tipGo.transform;
            float stageX = 16f + SideW + 16f;
            float cx = stageX + cell.anchoredPosition.x;
            float cy = Head - cell.anchoredPosition.y;
            float boxL = stageX + 18f + Cell + Gap + 6f;
            float boxR = stageX + StageW - 18f - Cell - Gap - 6f;
            float boxT = Head + 18f + Cell + Gap + 6f;
            float boxB = Head + 18f + 6f * (Cell + Gap) - Gap - 6f;
            float x;
            if (cx + Cell <= boxL) x = boxL;
            else if (cx >= boxR) x = boxR - Width;
            else x = Mathf.Clamp(cx + Cell * 0.5f - Width * 0.5f, boxL, boxR - Width);
            At(rt, x, Mathf.Max(cy, boxT), Width, 40f);
            var back = _tipGo.GetComponent<Image>();
            back.sprite = OnlineWindow.Rounded(10);
            back.type = Image.Type.Sliced;
            back.color = WardrobeLook.Popup;
            back.raycastTarget = false;
            var edge = _tipGo.GetComponent<Outline>();
            edge.effectColor = WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);
            var layout = _tipGo.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 10, 10);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            _tipGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            TipLine(title, 15, FontStyle.Bold, color);
            TipLine(about, 12, FontStyle.Normal, WardrobeLook.Faint);
            if (sections != null)
            {
                if (sections.Count == 0) TipLine(Lang.T("без прибавок"), 13, FontStyle.Normal, WardrobeLook.Label);
                foreach (var section in sections)
                {
                    TipRule();
                    TipLine(section.Title, 12, FontStyle.Bold, WardrobeLook.Accent);
                    foreach (var row in section.Rows) TipPair(row.Key, row.Value);
                }
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            float tall = rt.rect.height;
            float y = cy >= boxB ? Mathf.Max(Head + 6f, boxB - tall) : Mathf.Max(boxT, Mathf.Min(cy, boxB - tall));
            At(rt, x, y, Width, tall);
        }

        private static void TipRule()
        {
            var go = new GameObject("rule", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(_tipGo.transform, false);
            var image = go.GetComponent<Image>();
            image.color = WardrobeLook.Edge;
            image.raycastTarget = false;
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 1f;
        }

        private static void TipPair(string name, string value)
        {
            var go = new GameObject("row", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_tipGo.transform, false);
            var le = go.GetComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = 18f;
            var left = OnlineWindow.Label(go.transform, name, 13, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place(left.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), Vector2.zero);
            left.alignment = TextAnchor.MiddleLeft;
            left.raycastTarget = false;
            var right = OnlineWindow.Label(go.transform, value, 13, FontStyle.Bold, WardrobeLook.Bright);
            OnlineWindow.Place(right.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            right.alignment = TextAnchor.MiddleRight;
            right.raycastTarget = false;
        }

        private static void TipLine(string text, int size, FontStyle style, Color color)
        {
            var label = OnlineWindow.Label(_tipGo.transform, text, size, style, color);
            label.alignment = TextAnchor.UpperLeft;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
        }

        private static void Untip()
        {
            if (_tipGo != null) UnityEngine.Object.Destroy(_tipGo);
            _tipGo = null;
        }

        private static void Paint()
        {
            bool pending = false;
            foreach (var pair in Plain)
            {
                WardrobeThing thing;
                var icon = pair.Value;
                var holder = icon.transform.parent != null ? icon.transform.parent.parent : null;
                var frame = holder != null ? holder.GetComponent<Image>() : null;
                if (S.Worn.TryGetValue(pair.Key, out thing) && thing != null)
                {
                    icon.sprite = WardrobeIcons.Get(thing.Image);
                    icon.enabled = icon.sprite != null;
                    icon.color = Color.white;
                    if (icon.sprite == null) pending = true;
                    if (frame != null) frame.color = S.Fits(thing) ? (Color)WardrobeData.RarityColor(thing.Rarity) : WardrobeLook.Bad;
                }
                else
                {
                    icon.sprite = SlotSprite(pair.Key);
                    icon.enabled = icon.sprite != null;
                    icon.color = new Color(1f, 1f, 1f, 0.28f);
                    if (frame != null) frame.color = S.Unknown.ContainsKey(pair.Key) ? WardrobeLook.Bad : WardrobeLook.FieldEdge;
                }
            }
            _paintAt = pending ? Time.unscaledTime + 0.3f : 0f;
        }

        private static Sprite SlotSprite(int slot)
        {
            try { return AtlasUtils.getSlotIconSprite((ESlots.SlotType)slot); }
            catch { return null; }
        }

        private static void Choose(int slot)
        {
            if (_canvasGo == null || _side == null) return;
            Untip();
            CloseMenu();
            WardrobeArt.Close();
            WardrobeThing worn;
            string raw;
            if (S.Worn.TryGetValue(slot, out worn) && worn != null)
            {
                if (worn.Art && WardrobeData.ArtKinds(slot).Count > 0)
                {
                    WardrobePicker.Close();
                    WardrobeArt.Pop((RectTransform)_panelGo.transform, slot, 16f + SideW + 16f, Head, StageW, BodyH);
                    return;
                }
                Menu(slot, Lang.Game(worn.Name), WardrobeData.RarityColor(worn.Rarity), Lang.T("Снять"), CraftCalc.Crafted(worn.Id, worn.Name));
                return;
            }
            if (S.Unknown.TryGetValue(slot, out raw))
            {
                Menu(slot, Lang.Game(WardrobeState.Title(raw)) + Lang.T(" — нет в базе"), WardrobeLook.Label, Lang.T("Убрать"), 0);
                return;
            }
            WardrobePicker.Open(_side, slot);
        }

        private static void Skills()
        {
            if (_panelGo == null) return;
            CloseMenu();
            WardrobeArt.Close();
            if (WardrobeSkills.IsOpen) { WardrobeSkills.Close(); return; }
            WardrobeSkills.Open();
        }

        private static void Elixirs()
        {
            if (_panelGo == null) return;
            CloseMenu();
            WardrobeArt.Close();
            if (WardrobeElixirs.IsOpen) { WardrobeElixirs.Close(); return; }
            WardrobeElixirs.Open();
        }

        private static void Compare()
        {
            if (_panelGo == null) return;
            CloseMenu();
            WardrobeArt.Close();
            if (WardrobeCompare.IsOpen) { WardrobeCompare.Close(); return; }
            float x = 16f + SideW + 16f;
            WardrobeCompare.Open((RectTransform)_panelGo.transform, x, Head, PanelW - x - 16f, BodyH);
        }

        internal static void Replace(int slot)
        {
            CloseMenu();
            if (_canvasGo != null && _side != null) WardrobePicker.Open(_side, slot);
        }

        private static void Menu(int slot, string name, Color32 color, string offText, int thing)
        {
            RectTransform cell;
            if (_panelGo == null || !Cells.TryGetValue(slot, out cell) || cell == null) { WardrobePicker.Open(_side, slot); return; }
            bool craft = thing > 0;
            const float Width = 260f;
            float Height = craft ? 166f : 116f;
            float stageX = 16f + SideW + 16f;
            float cx = stageX + cell.anchoredPosition.x;
            float cy = Head - cell.anchoredPosition.y;
            float x = cx + Cell + 8f;
            if (x + Width > stageX + StageW) x = cx - 8f - Width;
            float y = Mathf.Clamp(cy, Head, Head + BodyH - Height);

            _menuGo = new GameObject("QoLWardrobeMenu", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
            _menuGo.transform.SetParent(_panelGo.transform, false);
            OnlineWindow.Place((RectTransform)_menuGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _menuGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            var catcher = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            catcher.callback.AddListener(data => MenuMiss(data as PointerEventData));
            _menuGo.GetComponent<EventTrigger>().triggers.Add(catcher);

            var box = Box(_menuGo.transform, "menu", x, y, Width, Height, WardrobeLook.Popup, 10);
            box.GetComponent<Image>().raycastTarget = true;
            var edge = box.gameObject.AddComponent<Outline>();
            edge.effectColor = WardrobeLook.Edge;
            edge.effectDistance = new Vector2(1f, -1f);
            var title = OnlineWindow.Label(box, name, 15, FontStyle.Bold, color);
            At(title.rectTransform, 12f, 8f, Width - 24f, 48f);
            title.alignment = TextAnchor.MiddleLeft;
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 10;
            title.resizeTextMaxSize = 15;
            float bw = (Width - 24f - 8f) / 2f;
            Place(GameButton(box, offText, () => { CloseMenu(); Pick(slot, null, false); }, true), 12f, 62f, bw, 42f);
            Place(GameButton(box, Lang.T("Заменить"), () => Replace(slot), false), 12f + bw + 8f, 62f, bw, 42f);
            if (craft) Place(GameButton(box, Lang.T("Рецепт в книге крафта"), () => { CloseMenu(); CraftCalc.ShowRecipe(thing); }, false), 12f, 112f, Width - 24f, 42f);
        }

        private static void MenuMiss(PointerEventData e)
        {
            var menu = _menuGo;
            CloseMenu();
            if (e == null || e.pointerCurrentRaycast.gameObject != menu) return;
            foreach (var pair in Cells)
                if (pair.Value != null && pair.Value.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(pair.Value, e.position, e.pressEventCamera))
                {
                    Choose(pair.Key);
                    return;
                }
        }

        private static bool CloseMenu()
        {
            if (_menuGo == null) return false;
            UnityEngine.Object.Destroy(_menuGo);
            _menuGo = null;
            return true;
        }

        private static void Refresh()
        {
            if (_canvasGo == null) return;
            var race = S.Race;
            var klass = S.Klass;
            var sub = S.Sub;
            if (_race != null) _race.text = race != null ? Lang.Game(race.Name) : "?";
            if (_gender != null) _gender.text = S.Gender == 2 ? Lang.T("женский") : Lang.T("мужской");
            if (_level != null) _level.text = S.Level.ToString();
            if (_class != null) _class.text = klass != null ? Lang.Game(klass.Name) : "?";
            if (_sub != null) _sub.text = sub != null ? Lang.Game(sub.Name) + " (" + sub.Level + ")" : (S.Level < 8 ? Lang.T("с 8 уровня") : Lang.T("нет"));
            var rank = S.RankInfo;
            if (_rank != null) _rank.text = S.ClassId == WardrobeData.Ranger ? Lang.T("рейнджеру нельзя") : (rank != null ? Lang.Game(rank.Name) : Lang.T("нет"));
            if (_skills != null)
            {
                _skills.text = WardrobeSkills.Caption(S);
                _skills.color = S.SkillFree < 0 ? WardrobeLook.Bad : WardrobeLook.Bright;
            }

            if (_elixirLabel != null) _elixirLabel.text = WardrobeElixirs.Caption();
            int free = S.Free;
            if (_free != null)
            {
                _free.text = Lang.F("Свободно: {0}", free);
                _free.color = free < 0 ? WardrobeLook.Bad : WardrobeLook.Accent;
            }
            for (int i = 0; i < 7; i++)
            {
                string value = S.Base(i).ToString();
                if (BaseInput[i] != null && !BaseInput[i].isFocused && BaseInput[i].text != value) BaseInput[i].SetTextWithoutNotify(value);
                if (TotalText[i] != null) TotalText[i].text = S.Total(i).ToString();
            }

            if (_rating != null) _rating.text = S.Rating.ToString();
            if (_life != null) _life.text = S.Life.ToString();
            if (_mana != null) _mana.text = S.Mana.ToString();
            if (_energy != null) _energy.text = S.Energy.ToString();
            for (int p = 0; p < 5; p++) if (ArmorText[p] != null) ArmorText[p].text = S.Armor(p).ToString();
            for (int m = 0; m < 3; m++) if (MagicText[m] != null) MagicText[m].text = S.Magic(m).ToString();
            if (_artRow != null)
            {
                int price = ArtPrice(S);
                if (_artRow.activeSelf != price > 0) _artRow.SetActive(price > 0);
                if (price > 0) _artPrice.text = price + " " + Plural(price, Lang.T("кристалл"), Lang.T("кристалла"), Lang.T("кристаллов"));
            }
            if (_buyRow != null)
            {
                string buy = BuyPrice(S);
                if (_buyRow.activeSelf != buy.Length > 0) _buyRow.SetActive(buy.Length > 0);
                if (buy.Length > 0) _buyPrice.text = buy;
            }

            if (_warn != null)
            {
                var text = new StringBuilder();
                if (S.Short) text.Append(Lang.T("На требования подкласса не хватает очков уровня.")).Append('\n');
                if (S.SkillFree < 0) text.Append(Lang.F("Общих умений больше, чем положено на этом уровне: лишних {0}", -S.SkillFree)).Append(".\n");
                if (sub != null)
                {
                    var miss = WardrobeSkills.Missing(S, sub.N);
                    if (miss.Count > 0) text.Append(Lang.F("«{0}» не взять, не хватает умений: {1}", Lang.Game(sub.Name), string.Join(", ", miss.ToArray()))).Append(".\n");
                }
                foreach (var pair in S.Worn)
                {
                    var thing = pair.Value;
                    if (S.Fits(thing)) continue;
                    var add = new int[7];
                    S.Missing(thing, add);
                    text.Append(Lang.F("Не действует «{0}»: не хватает {1}", Lang.Game(thing.Name), Gaps(add))).Append('\n');
                }
                if (S.Unknown.Count > 0)
                {
                    var names = new List<string>();
                    foreach (var pair in S.Unknown) names.Add(WardrobeData.SlotName(pair.Key).ToLowerInvariant() + " «" + Lang.Game(WardrobeState.Title(pair.Value)) + "»");
                    text.Append(Lang.T("Нет в базе вещей, в расчёт не идут: ")).Append(string.Join(", ", names.ToArray()))
                        .Append(WardrobeUpdate.Busy ? Lang.T(". Обновляю базу…") : Lang.T(". Вещи сохранены в манекене, «Обновить вещи» может их найти.")).Append('\n');
                }
                _warn.text = text.ToString();
            }
        }

        private static void Order()
        {
            if (_doll == null) return;
            if (!WardrobeDoll.Available())
            {
                _doll.enabled = false;
                _dollNote.text = Lang.T("Куклу рисует плагин NewAge2D, а он не установлен.");
                return;
            }
            var wear = new List<KeyValuePair<int, WardrobeThing>>();
            var sign = new StringBuilder();
            sign.Append(S.RaceId).Append('/').Append(S.Gender);
            foreach (int slot in VisualSlots)
            {
                WardrobeThing thing;
                if (!S.Worn.TryGetValue(slot, out thing) || thing == null) continue;
                wear.Add(new KeyValuePair<int, WardrobeThing>(slot, thing));
                sign.Append('|').Append(slot).Append(':').Append(thing.Image);
            }
            string key = sign.ToString();
            if (key == _dollSign) return;
            _dollSign = key;
            _dollJob = WardrobeDoll.Request(S.RaceId, S.Gender, DollScale, wear);
            if (_dollJob == 0) { _dollNote.text = Lang.T("Кукла не рисуется, подробности в журнале мода."); return; }
            if (!_doll.enabled) _dollNote.text = Lang.T("Рисую куклу…");
        }
    }
}
