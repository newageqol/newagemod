using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Market;
using Transport.Messages.Responses.Things.Thingtabs;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class MarketEdit
    {
        private const string RowName = "QoLOfferRow";
        private const float Unlimited = 99999f;
        private const float RenewPatience = 2f;
        private static readonly Color MineTint = new Color(0.78f, 1f, 0.70f, 1f);
        private static readonly Dictionary<int, MarketPriceRestrictionMessage> Known = new Dictionary<int, MarketPriceRestrictionMessage>();

        private static OfferChange _live;
        private static INetworkConnection _on;
        private static MarketProposalListDialog _window;
        private static Action _look;
        private static float _lookAt;

        internal static bool Asking { get; private set; }

        internal static void Dress<T>(ThingHintDialogBase<T> dialog, IGeneralThingInfoDescription thing)
        {
            if (dialog == null || thing == null || dialog.ContextWindow != EThingContextWindow.WINDOW_UNITY3D_MARKET_SELLER_OFFERS) return;
            try
            {
                var panel = dialog.actionPanel;
                var host = dialog.actionButtonsParent;
                if (panel == null || host == null || panel.parent == null || panel.parent.Find(RowName) != null) return;
                var row = UnityEngine.Object.Instantiate(panel.gameObject, panel.parent);
                row.name = RowName;
                row.transform.SetSiblingIndex(panel.GetSiblingIndex());
                var place = Twin(row.transform, panel, host);
                Unity3DHelper.RemoveChildren(place);
                Add(place, VisualPrefabsHolder.Instance.GreenButtonPrefab, Lang.T("Посмотреть лот"), () =>
                {
                    if (_look != null) return;
                    _lookAt = Time.unscaledTime;
                    _look = () =>
                    {
                        if (dialog != null && MarketLook.Look(thing.ThingId, thing.Name)) dialog.Close();
                    };
                    Market.Refresh(OfferChange.Mine, Market.OfferTab);
                });
                row.SetActive(true);
            }
            catch (Exception e) { Journal.Fault("[offer] buttons: " + e.Message); }
        }

        internal static void Renewed()
        {
            var look = _look;
            if (look == null) return;
            _look = null;
            try { look(); }
            catch (Exception e) { Journal.Fault("[offer] opening the lots: " + e.Message); }
        }

        private static Transform Twin(Transform copy, Transform origin, Transform inner)
        {
            if (inner == origin) return copy;
            return Twin(copy, origin, inner.parent).GetChild(inner.GetSiblingIndex());
        }

        private static void Add(Transform place, GameObject prefab, string text, Action act)
        {
            var button = UnityEngine.Object.Instantiate(prefab).GetComponent<Button>();
            button.GetComponentInChildren<Text>().text = text;
            button.onClick.AddListener(() =>
            {
                try { act(); }
                catch (Exception e) { Journal.Fault("[offer] button: " + e.Message); }
            });
            button.transform.SetParent(place, false);
        }

        internal static void Row(MarketProposalListItemRowItemRenderer row)
        {
            var lot = row.Data;
            if (lot == null) return;
            int me = GameState.MyId();
            bool mine = me != 0 && lot.SellerId == me;
            var label = row.BuyButtonText;
            var terms = OfferTerms.Of(lot.Quantity, lot.Price, lot.SingleSlot);
            int offer = mine && lot.ThingDescription != null ? Market.OfferOf(lot.MarketContentId, lot.ThingDescription.ThingId, terms) : 0;
            MarketOwnRow.Paint(row, mine, mine && offer == 0, MineTint);
            if (offer == 0)
            {
                ResourceStrings.LocalizeText(label, "gui.market.proposal_list_dialog.buy_button");
                return;
            }
            if (label != null) label.text = Lang.T("Изменить");
            row.BuyButton.onClick.RemoveAllListeners();
            row.BuyButton.onClick.AddListener(() =>
                Begin(offer, lot.ThingDescription, terms, row.GetComponentInParent<MarketProposalListDialog>()));
        }

        private static void Begin(int offer, IGeneralThingInfoDescription thing, OfferTerms terms, MarketProposalListDialog window)
        {
            if (_live != null) return;
            if (Market.Busy) { Notice.Show(Lang.T("Рынок ещё выставляет или снимает лоты, подожди"), 4f); return; }
            var nc = NetworkConnection.Instance;
            if (nc == null || !nc.IsConnected()) return;
            _window = window;
            var change = new OfferChange
            {
                Offer = offer,
                Thing = thing.ThingId,
                Subtype = (int)thing.ThingSubType,
                OfferTab = Market.OfferTab,
                Durable = thing.MaxDurability.HasValue,
                Send = Market.Send,
                Read = text => ResourceStrings.GetString(text),
            };
            if (!change.Durable) Known.TryGetValue(change.Thing, out change.Rough);
            change.Ask = why => Open(change, thing, why);
            change.End = (text, changed) => Over(change, text, changed);
            _live = change;
            Market.Settle();
            Bind(nc);
            Safe(live => live.Start(terms));
        }

        private static void Bind(INetworkConnection nc)
        {
            if (_on != null)
            {
                _on.RemoveMessageListener(ResponseConsts.THING_TYPE_TABS_RESPONSE, OnTabs);
                _on.RemoveMessageListener(ResponseConsts.THING_TAB_INVENTORY_RESPONSE, OnBag);
                _on.RemoveMessageListener(ResponseConsts.GET_MARKET_PRICE_RESTRICTION_RESPONSE, OnLimits);
                _on.RemoveMessageListener(ResponseConsts.THING_CONTEXT_ACTION_RESPONSE, OnAction);
            }
            _on = nc;
            if (nc == null) return;
            nc.AddMessageListener(ResponseConsts.THING_TYPE_TABS_RESPONSE, OnTabs);
            nc.AddMessageListener(ResponseConsts.THING_TAB_INVENTORY_RESPONSE, OnBag);
            nc.AddMessageListener(ResponseConsts.GET_MARKET_PRICE_RESTRICTION_RESPONSE, OnLimits);
            nc.AddMessageListener(ResponseConsts.THING_CONTEXT_ACTION_RESPONSE, OnAction);
        }

        private static void OnTabs(object m) => Safe(live => live.OnTabs(m as ThingTypeTabsResponseMessage));

        private static void OnBag(object m) => Safe(live => live.OnBag(m as ThingTabInventoryResponseMessage));

        private static void OnAction(object m) => Safe(live => live.OnAction(m as ThingContextActionResponseMessage));

        private static void OnLimits(object m) => Safe(live =>
        {
            live.OnLimits(m as MarketPriceRestrictionMessage);
            var fresh = live.Limits ?? live.Rough;
            if (fresh != null && !live.Durable) Known[live.Thing] = fresh;
        });

        private static void Safe(Action<OfferChange> act)
        {
            var live = _live;
            if (live == null) return;
            try { act(live); }
            catch (Exception e)
            {
                Journal.Fault("[offer] " + live.Stage + ": " + e.Message);
                if (ReferenceEquals(_live, live)) live.Lost();
            }
        }

        internal static void Tick()
        {
            if (_look != null && Time.unscaledTime - _lookAt > RenewPatience) Renewed();
            if (_live == null) return;
            var nc = NetworkConnection.Instance;
            if (nc == null || !ReferenceEquals(nc, _on) || !nc.IsConnected()) { Safe(live => live.Lost()); return; }
            Safe(live => live.Tick(Time.unscaledTime));
        }

        private static void Over(OfferChange change, string text, bool changed)
        {
            if (!ReferenceEquals(_live, change)) return;
            _live = null;
            Market.Settle();
            Bind(null);
            var window = _window;
            _window = null;
            if (text != null) Notice.Show(text, 6f);
            if (!changed) return;
            try { if (window != null) window.Close(); }
            catch (Exception e) { Journal.Caught("[offer] closing the lots: " + e.Message); }
            var nc = NetworkConnection.Instance;
            if (nc != null && nc.IsConnected()) Market.Refresh(OfferChange.Mine, change.OfferTab);
        }

        internal static void Learn(PutOnMarketConfirmDialogParams dialogParams)
        {
            var thing = dialogParams?.ThingDescription;
            if (Asking || thing == null || thing.MaxDurability.HasValue || dialogParams.MarketPriceRestrictionMessage == null) return;
            Known[thing.ThingId] = dialogParams.MarketPriceRestrictionMessage;
        }

        private static void Open(OfferChange change, IGeneralThingInfoDescription thing, string why)
        {
            if (why == null && _window == null) { change.Cancel(); return; }
            var limits = change.Limits ?? change.Rough;
            bool blind = limits == null;
            var shown = why == null ? change.Now : change.Want;
            limits = new MarketPriceRestrictionMessage(change.Most,
                blind ? new UserCashMessage { Talls = 0f, Gold = 0f } : limits.MinPrice,
                new UserCashMessage { Talls = shown.Talls, Gold = shown.Gold },
                blind ? new UserCashMessage { Talls = Unlimited, Gold = Unlimited } : limits.MaxPrice);

            if (why != null) Notice.Show(why + "\n" + Lang.T("Вещь уже снята с продажи. Если закрыть окно, она останется в сумке"), 8f);
            bool answered = false;
            var filled = default(OfferTerms);
            var dialog = DialogFactory.GetPutOnMarketConfirmDialog();
            Asking = true;
            try
            {
                dialog.ShowDialog(new PutOnMarketConfirmDialogParams(Lang.T("Изменить предложение"), result =>
                {
                    answered = true;
                    if (result == EMessageBoxResult.MB_OK) Safe(live =>
                    {
                        var answer = Answer(dialog);
                        live.Agree(why == null && answer.Same(filled) ? live.Now : answer);
                    });
                    else Safe(live => live.Cancel());
                }, "messages.confirmsprice.market.put_on_market.message", thing, limits), ECanvasType.ModalWindow);
            }
            finally { Asking = false; }
            dialog.OnDialogDestroy += () =>
            {
                if (!answered && ReferenceEquals(_live, change)) Safe(live => live.Cancel());
            };
            Fill(dialog, shown, blind);
            filled = Answer(dialog);
            Market.Preset(shown.Count);
        }

        private static OfferTerms Answer(PutOnMarketConfirmDialog dialog) => new OfferTerms
        {
            Quantity = dialog.GetQuantity() ?? 1,
            Talls = Typed(dialog.TallPriceInputField),
            Gold = dialog.GoldPriceWrapper.activeSelf ? Typed(dialog.GoldPriceInputField) : 0f,
            Single = dialog.IsSingleSlot,
            Lots = Market.Lots,
        };

        private static float Typed(PutOnMarketCurrencyInputField field) =>
            float.TryParse(field.InputField.text, NumberStyles.Float, CultureInfo.InvariantCulture, out float price) ? (float)Math.Round(price, 2) : 0f;

        private static void Fill(PutOnMarketConfirmDialog dialog, OfferTerms terms, bool blind)
        {
            var quantity = dialog.QuantityInputField;
            var single = dialog.SingleLotCheckBox;
            quantity.ApplyValue(terms.Quantity, true);
            bool lot = terms.Single && single.gameObject.activeSelf;
            if (single.isOn != lot) single.isOn = lot;
            ResourceStrings.LocalizeText(dialog.PriceCaptionText, lot
                ? "messages.confirmsprice.market.put_on_market.elements.lotprice"
                : "messages.confirmsprice.market.put_on_market.elements.singleprice");
            int times = lot ? quantity.GetValue() ?? 1 : 1;
            Price(dialog.TallPriceInputField, terms.Talls, times, blind);
            if (dialog.GoldPriceWrapper.activeSelf) Price(dialog.GoldPriceInputField, terms.Gold, times, blind);
            var talls = new PriceTurn();
            var gold = new PriceTurn();
            single.onValueChanged.AddListener(on =>
            {
                int count = quantity.GetValue() ?? 1;
                if (count < 2) return;
                talls.Turn(dialog.TallPriceInputField, on, count);
                if (dialog.GoldPriceWrapper.activeSelf) gold.Turn(dialog.GoldPriceInputField, on, count);
            });
        }

        private static void Price(PutOnMarketCurrencyInputField field, float price, int times, bool blind)
        {
            field.Quantity = times;
            field.ApplyValue(price);
            if (!blind) return;
            field.MinButton.gameObject.SetActive(false);
            field.MaxButton.gameObject.SetActive(false);
        }
    }

    internal sealed class PriceTurn
    {
        private string _from;
        private string _to;
        private int _count;

        internal void Turn(PutOnMarketCurrencyInputField field, bool lot, int count)
        {
            string text = field.InputField.text;
            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float price)) return;
            field.ApplyValue(Next(text, price, lot, count));
            _to = field.InputField.text;
        }

        internal float Next(string text, float price, bool lot, int count)
        {
            bool back = _from != null && text == _to && count == _count;
            float next = back ? float.Parse(_from, CultureInfo.InvariantCulture) : lot ? price * count : price / count;
            _from = text;
            _to = OfferTerms.Amount(next);
            _count = count;
            return next;
        }
    }

    internal sealed class MarketOwnRow : MonoBehaviour
    {
        private Image _back;
        private Color _usual;
        private CanvasGroup _button;

        internal static void Paint(MarketProposalListItemRowItemRenderer row, bool mine, bool bare, Color tint)
        {
            var own = row.GetComponent<MarketOwnRow>();
            if (own == null)
            {
                if (!mine) return;
                own = row.gameObject.AddComponent<MarketOwnRow>();
                own._back = row.GetComponent<Image>();
                if (own._back != null) own._usual = own._back.color;
                var button = row.BuyButton.gameObject;
                own._button = button.GetComponent<CanvasGroup>() ?? button.AddComponent<CanvasGroup>();
            }
            if (own._back != null) own._back.color = mine ? own._usual * tint : own._usual;
            own._button.alpha = bare ? 0f : 1f;
            own._button.interactable = !bare;
            own._button.blocksRaycasts = !bare;
        }
    }

    [HarmonyPatch(typeof(ThingHintDialog), nameof(ThingHintDialog.FillInventoryThingFields))]
    internal static class MarketEditThingPatch
    {
        private static void Postfix(ThingHintDialog __instance, IGeneralThingInfoDescription generalThingInfo) => MarketEdit.Dress(__instance, generalThingInfo);
    }

    [HarmonyPatch(typeof(PrescriptionHintDialog), nameof(PrescriptionHintDialog.FillFields))]
    internal static class MarketEditRecipePatch
    {
        private static void Postfix(PrescriptionHintDialog __instance, IGeneralThingInfoDescription generalThingInfo) => MarketEdit.Dress(__instance, generalThingInfo);
    }

    [HarmonyPatch(typeof(MarketProposalListItemRowItemRenderer), nameof(MarketProposalListItemRowItemRenderer.UpdateView))]
    internal static class MarketEditRowPatch
    {
        private static void Postfix(MarketProposalListItemRowItemRenderer __instance)
        {
            try { MarketEdit.Row(__instance); }
            catch (Exception e) { Journal.Caught("[offer] own lot row: " + e.Message); }
        }
    }
}
