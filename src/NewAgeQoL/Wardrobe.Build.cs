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
        private static void Build()
        {
            Close();
            var go = new GameObject("QoLWardrobe", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasGo = go;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 830;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            UiScale.Own(scaler);
            go.AddComponent<WardrobeTicker>();

            var backGo = new GameObject("backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            backGo.transform.SetParent(go.transform, false);
            var brt = (RectTransform)backGo.transform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            backGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            backGo.GetComponent<Button>().onClick.AddListener(Close);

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

            var title = OnlineWindow.Label(_panelGo.transform, Lang.T("Переодевалка"), 22, FontStyle.Bold, WardrobeLook.Bright);
            At(title.rectTransform, 20f, 12f, 400f, 36f);
            title.alignment = TextAnchor.MiddleLeft;
            _stamp = OnlineWindow.Label(_panelGo.transform, "", 12, FontStyle.Normal, WardrobeLook.Faint);
            At(_stamp.rectTransform, 200f, 20f, 560f, 24f);
            _stamp.alignment = TextAnchor.MiddleLeft;
            _updateNote = OnlineWindow.Label(_panelGo.transform, "", 12, FontStyle.Normal, WardrobeLook.Label);
            At(_updateNote.rectTransform, 760f, 14f, PanelW - 760f - 250f, 36f);
            _updateNote.alignment = TextAnchor.MiddleRight;
            _updateNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            _updateNote.resizeTextForBestFit = true;
            _updateNote.resizeTextMinSize = 9;
            _updateNote.resizeTextMaxSize = 12;
            _update = GameButton(_panelGo.transform, Lang.T("Обновить вещи"), () =>
            {
                WardrobeUpdate.Start();
                Status();
            }, false).GetComponent<Button>();
            At((RectTransform)_update.transform, PanelW - 236f, 12f, 170f, 38f);
            OnlineWindow.MakeCloseButton(_panelGo.transform, Close);
            _statusSeen = null;
            Status();

            var stripGo = new GameObject("manikins", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            stripGo.transform.SetParent(_panelGo.transform, false);
            var strip = (RectTransform)stripGo.transform;
            At(strip, 16f, 56f, StripW, 48f);
            _add = Arrow(_panelGo.transform, Lang.T("+ Новый"), NewOne);
            At((RectTransform)_add.transform, 16f + StripW + 8f, 56f, PanelW - 32f - StripW - 8f, 48f);
            _add.GetComponent<Image>().color = WardrobeLook.Button;
            var addLabel = _add.GetComponentInChildren<Text>();
            if (addLabel != null) { addLabel.color = WardrobeLook.Accent; addLabel.fontSize = 16; }
            var stripBack = stripGo.GetComponent<Image>();
            stripBack.color = new Color(0f, 0f, 0f, 0f);
            stripBack.sprite = OnlineWindow.Rounded(10);
            stripBack.type = Image.Type.Sliced;
            var tabsGo = new GameObject("tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            tabsGo.transform.SetParent(strip, false);
            _tabs = (RectTransform)tabsGo.transform;
            _tabs.anchorMin = new Vector2(0f, 0f);
            _tabs.anchorMax = new Vector2(0f, 1f);
            _tabs.pivot = new Vector2(0f, 0.5f);
            _tabs.offsetMin = Vector2.zero;
            _tabs.offsetMax = Vector2.zero;
            var row = tabsGo.GetComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(4, 4, 4, 4);
            row.spacing = 6f;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            tabsGo.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = stripGo.GetComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            scroll.content = _tabs;
            scroll.viewport = strip;
            Tabs();

            _side = Box(_panelGo.transform, "side", 16f, Head, SideW, BodyH, WardrobeLook.Card, 10);
            _stage = Box(_panelGo.transform, "stage", 16f + SideW + 16f, Head, StageW, BodyH, WardrobeLook.Stage, 10);
            var result = Box(_panelGo.transform, "result", 16f + SideW + 16f + StageW + 16f, Head, ResultW, BodyH, WardrobeLook.Card, 10);

            BuildSide();
            BuildStage();
            BuildResult(result);
        }

        private static void BuildSide()
        {
            float y = 12f;
            _nameInput = OnlineWindow.MakeInput(_side, 194f, Lang.T("название манекена"));
            At((RectTransform)_nameInput.transform, 12f, y, 194f, 34f);
            _nameInput.characterLimit = WardrobeStore.MaxTitle;
            WardrobeLook.Style(_nameInput);
            _nameInput.onEndEdit.AddListener(Rename);
            var copy = GameButton(_side, Lang.T("Копировать"), CopyActive, false);
            At(copy, 212f, y, 128f, 34f);
            var delete = GameButton(_side, Lang.T("Удалить"), DeleteActive, true);
            At(delete, 346f, y, 82f, 34f);
            Named();
            y += 44f;
            _race = Cycler(_side, Lang.T("Раса"), y, step => Turn(Race, step));
            y += 36f;
            _gender = Cycler(_side, Lang.T("Пол"), y, step => { if (S.RaceId != 9) S.Gender = S.Gender == 2 ? 1 : 2; Changed(true); });
            y += 36f;
            _level = Cycler(_side, Lang.T("Уровень"), y, step => { S.Level += step; Changed(false); });
            y += 36f;
            _class = Cycler(_side, Lang.T("Класс"), y, step => Turn(Klass, step));
            y += 36f;
            _sub = Cycler(_side, Lang.T("Подкласс"), y, step => { StepSub(step); Changed(true); });
            y += 36f;
            _rank = Cycler(_side, Lang.T("Крепость"), y, step => { StepRank(step); Changed(true); });
            y += 36f;
            _skills = Opener(_side, Lang.T("Умения"), y, Skills);
            y += 44f;

            float bw = (SideW - 24f - 18f) / 4f;
            Place(GameButton(_side, Lang.T("Как у меня"), Mine, false), 12f, y, bw, 38f);
            Place(GameButton(_side, Lang.T("Сравнить"), Compare, false), 12f + bw + 6f, y, bw, 38f);
            var elixirs = GameButton(_side, WardrobeElixirs.Caption(), Elixirs, false);
            Place(elixirs, 12f + (bw + 6f) * 2f, y, bw, 38f);
            _elixirLabel = elixirs.GetComponentInChildren<Text>();
            Place(GameButton(_side, Lang.T("Обнулить"), () => { S.Undress(); S.Sober(); WardrobeSkills.Unlearn(S); S.Minimum(); Changed(true); }, true), 12f + (bw + 6f) * 3f, y, bw, 38f);
            y += 50f;

            Header(_side, Lang.T("Характеристики"), y);
            _free = OnlineWindow.Label(_side, "", 15, FontStyle.Bold, WardrobeLook.Accent);
            At(_free.rectTransform, SideW - 220f, y, 208f, 30f);
            _free.alignment = TextAnchor.MiddleRight;
            y += 34f;

            var capBase = OnlineWindow.Label(_side, Lang.T("база"), 12, FontStyle.Normal, WardrobeLook.Faint);
            At(capBase.rectTransform, 130f, y, 110f, 18f);
            var capTotal = OnlineWindow.Label(_side, Lang.T("итог"), 12, FontStyle.Normal, WardrobeLook.Faint);
            At(capTotal.rectTransform, 244f, y, 80f, 18f);
            y += 20f;

            for (int n = 0; n < 7; n++)
            {
                int i = WardrobeData.StatOrder[n];
                int stat = i;
                var row = Box(_side, "stat" + i, 12f, y, SideW - 24f, 34f, WardrobeLook.Stripe(n), 6);
                var name = OnlineWindow.Label(row, Lang.T(WardrobeData.StatNames[i]), 15, FontStyle.Normal, WardrobeLook.Label);
                At(name.rectTransform, 10f, 0f, 116f, 34f);
                name.alignment = TextAnchor.MiddleLeft;
                BaseInput[i] = WardrobeArt.Number(row, 90f, 5);
                At((RectTransform)BaseInput[i].transform, 128f, 3f, 90f, 28f);
                BaseInput[i].onEndEdit.AddListener(value =>
                {
                    int number;
                    if (int.TryParse(value, out number)) SetBase(stat, number);
                    else Refresh();
                });
                TotalText[i] = OnlineWindow.Label(row, "", 16, FontStyle.Bold, WardrobeLook.Bright);
                At(TotalText[i].rectTransform, 232f, 0f, 80f, 34f);
                var minus = Arrow(row, "−", () => Lower(stat));
                At((RectTransform)minus.transform, SideW - 24f - 84f, 3f, 38f, 28f);
                var plus = Arrow(row, "+", () => Raise(stat));
                At((RectTransform)plus.transform, SideW - 24f - 42f, 3f, 38f, 28f);
                y += 36f;
            }
        }

        private static void BuildStage()
        {
            float cols = StageW - 2f * 18f - Cell;
            for (int i = 0; i < LeftSlots.Length; i++) MakeCell(LeftSlots[i], 18f, 18f + i * (Cell + Gap));
            for (int i = 0; i < RightSlots.Length; i++) MakeCell(RightSlots[i], 18f + cols, 18f + i * (Cell + Gap));
            float relicW = RelicSlots.Length * Cell + (RelicSlots.Length - 1) * Gap;
            float relicX = (StageW - relicW) * 0.5f;
            for (int i = 0; i < RelicSlots.Length; i++) MakeCell(RelicSlots[i], relicX + i * (Cell + Gap), 18f);
            float handW = HandSlots.Length * Cell + (HandSlots.Length - 1) * Gap;
            float handX = (StageW - handW) * 0.5f;
            float handY = 18f + 6f * (Cell + Gap);
            for (int i = 0; i < HandSlots.Length; i++) MakeCell(HandSlots[i], handX + i * (Cell + Gap), handY);

            float boxX = 18f + Cell + Gap;
            float boxY = 18f + Cell + Gap;
            var boxGo = new GameObject("doll", typeof(RectTransform), typeof(RectMask2D));
            boxGo.transform.SetParent(_stage, false);
            _dollBox = (RectTransform)boxGo.transform;
            At(_dollBox, boxX, boxY, StageW - 2f * boxX, handY - boxY - Gap);

            var dollGo = new GameObject("picture", typeof(RectTransform), typeof(RawImage));
            dollGo.transform.SetParent(_dollBox, false);
            _doll = dollGo.GetComponent<RawImage>();
            _doll.raycastTarget = false;
            _doll.enabled = false;

            _dollNote = OnlineWindow.Label(_dollBox, "", 14, FontStyle.Normal, WardrobeLook.Label);
            OnlineWindow.Place(_dollNote.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 10f), new Vector2(-10f, -10f));
            _dollNote.horizontalOverflow = HorizontalWrapMode.Wrap;

            MakePlain();
        }

        private static void BuildResult(RectTransform result)
        {
            float y = 12f;
            Header(result, Lang.T("Рейтинг"), y);
            _rating = OnlineWindow.Label(result, "", 30, FontStyle.Bold, WardrobeLook.Accent);
            At(_rating.rectTransform, ResultW - 180f, y - 4f, 168f, 40f);
            _rating.alignment = TextAnchor.MiddleRight;
            y += 48f;
            _life = Line(result, Lang.T("Жизнь"), y); y += 28f;
            _mana = Line(result, Lang.T("Мана"), y); y += 28f;
            _energy = Line(result, Lang.T("Энергия"), y); y += 36f;
            Header(result, Lang.T("Броня"), y); y += 32f;
            for (int p = 0; p < 5; p++) { ArmorText[p] = Line(result, Lang.T(WardrobeData.ArmorNames[p]), y); y += 26f; }
            y += 8f;
            Header(result, Lang.T("Защита от магии"), y); y += 32f;
            for (int m = 0; m < 3; m++) { MagicText[m] = Line(result, Lang.T(WardrobeData.MagicNames[m]), y); y += 26f; }
            y += 10f;
            _warn = OnlineWindow.Label(result, "", 13, FontStyle.Normal, WardrobeLook.Bad);
            At(_warn.rectTransform, 12f, y, ResultW - 24f, BodyH - y - 10f - ArtRowH * 2f);
            _warn.alignment = TextAnchor.UpperLeft;
            _warn.horizontalOverflow = HorizontalWrapMode.Wrap;
            _warn.verticalOverflow = VerticalWrapMode.Truncate;

            _artRow = new GameObject("artPrice", typeof(RectTransform));
            _artRow.transform.SetParent(result, false);
            var row = (RectTransform)_artRow.transform;
            At(row, 0f, BodyH - ArtRowH - 6f, ResultW, ArtRowH);
            var line = new GameObject("line", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(row, false);
            line.GetComponent<Image>().color = WardrobeLook.Edge;
            line.GetComponent<Image>().raycastTarget = false;
            At((RectTransform)line.transform, 14f, 0f, ResultW - 28f, 1f);
            var name = OnlineWindow.Label(row, Lang.T("Артефакты"), 15, FontStyle.Normal, WardrobeLook.Label);
            At(name.rectTransform, 18f, 10f, 120f, 28f);
            name.alignment = TextAnchor.MiddleLeft;
            _artPrice = OnlineWindow.Label(row, "", 16, FontStyle.Bold, WardrobeLook.Accent);
            At(_artPrice.rectTransform, 140f, 10f, ResultW - 156f, 28f);
            _artPrice.alignment = TextAnchor.MiddleRight;
            _artPrice.resizeTextForBestFit = true;
            _artPrice.resizeTextMinSize = 11;
            _artPrice.resizeTextMaxSize = 16;
            _artRow.SetActive(false);

            _buyRow = new GameObject("buyPrice", typeof(RectTransform));
            _buyRow.transform.SetParent(result, false);
            var buy = (RectTransform)_buyRow.transform;
            At(buy, 0f, BodyH - ArtRowH * 2f - 6f, ResultW, ArtRowH);
            var buyLine = new GameObject("line", typeof(RectTransform), typeof(Image));
            buyLine.transform.SetParent(buy, false);
            buyLine.GetComponent<Image>().color = WardrobeLook.Edge;
            buyLine.GetComponent<Image>().raycastTarget = false;
            At((RectTransform)buyLine.transform, 14f, 0f, ResultW - 28f, 1f);
            var buyName = OnlineWindow.Label(buy, Lang.T("Покупка"), 15, FontStyle.Normal, WardrobeLook.Label);
            At(buyName.rectTransform, 18f, 10f, 100f, 28f);
            buyName.alignment = TextAnchor.MiddleLeft;
            _buyPrice = OnlineWindow.Label(buy, "", 16, FontStyle.Bold, WardrobeLook.Accent);
            At(_buyPrice.rectTransform, 110f, 10f, ResultW - 126f, 28f);
            _buyPrice.alignment = TextAnchor.MiddleRight;
            _buyPrice.resizeTextForBestFit = true;
            _buyPrice.resizeTextMinSize = 10;
            _buyPrice.resizeTextMaxSize = 16;
            _buyRow.SetActive(false);
        }

        internal static string BuyPrice(WardrobeState s)
        {
            var sum = new double[Currencies.Length];
            int unpriced = 0;
            foreach (var pair in s.Worn)
            {
                var thing = pair.Value;
                if (thing == null || thing.Art) continue;
                if (thing.Price.Count == 0) { unpriced++; continue; }
                for (int i = 0; i < Currencies.Length; i++)
                {
                    double value;
                    if (thing.Price.TryGetValue(Currencies[i], out value)) sum[i] += value;
                }
            }
            var parts = new List<string>();
            for (int i = 0; i < Currencies.Length; i++)
                if (sum[i] > 0.0001) parts.Add(Lang.T(CurrencyNames[i]) + " " + Money(sum[i]));
            if (unpriced > 0) parts.Add(Lang.F("без цены: {0}", unpriced));
            return string.Join(" · ", parts.ToArray());
        }

        private static string Money(double value)
        {
            var culture = CultureInfo.GetCultureInfo("ru-RU");
            return Math.Abs(value - Math.Round(value)) < 0.005 ? Math.Round(value).ToString("#,0", culture) : value.ToString("#,0.##", culture);
        }

        internal static int ArtPrice(WardrobeState s)
        {
            int sum = 0;
            var seen = new HashSet<WardrobeThing>();
            foreach (var pair in s.Worn)
            {
                var thing = pair.Value;
                if (thing == null || !thing.Art || !seen.Add(thing)) continue;
                var rule = WardrobeData.ArtRule(thing.Sub, thing.ItemLevel);
                if (rule != null) sum += rule.Price;
            }
            return sum;
        }

        private static void MakeCell(int slot, float x, float y)
        {
            var go = new GameObject("slot" + slot, typeof(RectTransform));
            go.transform.SetParent(_stage, false);
            var rt = (RectTransform)go.transform;
            At(rt, x, y, Cell, Cell);
            Cells[slot] = rt;
        }

        private static void MakePlain()
        {
            foreach (var pair in Cells) MakePlainCell(pair.Key, pair.Value);
        }

        private static void MakePlainCell(int slot, RectTransform cell)
        {
            if (Plain.ContainsKey(slot)) return;
            var frameGo = new GameObject("frame", typeof(RectTransform), typeof(Image), typeof(Button), typeof(EventTrigger));
            frameGo.transform.SetParent(cell, false);
            OnlineWindow.Place((RectTransform)frameGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var frame = frameGo.GetComponent<Image>();
            frame.sprite = OnlineWindow.Rounded(10);
            frame.type = Image.Type.Sliced;
            frame.color = WardrobeLook.FieldEdge;
            var button = frameGo.GetComponent<Button>();
            button.targetGraphic = frame;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() => Choose(slot));
            var trigger = frameGo.GetComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(data => Tip(slot));
            trigger.triggers.Add(enter);
            var leave = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            leave.callback.AddListener(data => Untip());
            trigger.triggers.Add(leave);
            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(data =>
            {
                var e = data as PointerEventData;
                if (e != null && e.button == PointerEventData.InputButton.Right) Choose(slot);
            });
            trigger.triggers.Add(click);
            var innerGo = new GameObject("inner", typeof(RectTransform), typeof(Image));
            innerGo.transform.SetParent(frameGo.transform, false);
            OnlineWindow.Place((RectTransform)innerGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var inner = innerGo.GetComponent<Image>();
            inner.sprite = OnlineWindow.Rounded(9);
            inner.type = Image.Type.Sliced;
            inner.color = WardrobeLook.Field;
            inner.raycastTarget = false;
            var iconGo = new GameObject("icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(innerGo.transform, false);
            OnlineWindow.Place((RectTransform)iconGo.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(5f, 5f), new Vector2(-5f, -5f));
            var icon = iconGo.GetComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Plain[slot] = icon;
        }
    }
}
