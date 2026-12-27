using System;
using System.Collections.Generic;
using System.Globalization;
using Transport.Messages.Common.User;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Market;
using Transport.Messages.Responses.Things.Thingtabs;
using UnityEngine;

namespace NewAgeQoL
{
    internal enum OfferStage { Tabs, Bag, Rates, Ask, Remove, Limits, Fix, Put, Over }

    internal struct OfferTerms
    {
        internal int Quantity;
        internal float Talls;
        internal float Gold;
        internal bool Single;
        internal int Lots;

        internal int Count => Math.Max(1, Lots);

        internal static OfferTerms Of(int quantity, UserCashMessage price, bool single) => new OfferTerms
        {
            Quantity = quantity,
            Talls = price?.Talls ?? 0f,
            Gold = price?.Gold ?? 0f,
            Single = single && quantity > 1,
        };

        internal bool Same(OfferTerms other) =>
            Quantity == other.Quantity && Count == other.Count && Single == other.Single && Mathf.Abs(Talls - other.Talls) < 0.005f && Mathf.Abs(Gold - other.Gold) < 0.005f;

        internal bool Alike(OfferTerms other)
        {
            other.Single = Single;
            return Same(other);
        }

        internal string Cost() => Talls > 0f && Gold > 0f ? Lang.F("{0} талл. и {1} зол.", Amount(Talls), Amount(Gold))
            : Gold > 0f ? Lang.F("{0} зол.", Amount(Gold)) : Lang.F("{0} талл.", Amount(Talls));

        internal string Text()
        {
            string one = Single ? Lang.F("лот {0} шт. за {1}", Quantity, Cost()) : Lang.F("{0} шт. по {1}", Quantity, Cost());
            return Count > 1 ? Lang.F("{0}, лотов: {1}", one, Count) : one;
        }

        internal static string Amount(float value) => Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);
    }

    internal struct BagEntry
    {
        internal int Id;
        internal int Quantity;
        internal int Tab;
    }

    internal sealed class OfferChange
    {
        internal const int PutOnMarket = 0x1000;
        internal const int RemoveFromSale = 0x40;
        internal const int Shelf = -103;
        internal const int Mine = -107;
        internal const int AllTab = 18;
        internal const float Patience = 8f;
        internal const float RatePatience = 2f;

        private static readonly Dictionary<int, int> TabOf = new Dictionary<int, int>();

        internal int Offer;
        internal int Thing;
        internal int Subtype;
        internal int OfferTab;
        internal bool Durable;
        internal OfferTerms Now;
        internal OfferTerms Want;
        internal MarketPriceRestrictionMessage Limits;
        internal MarketPriceRestrictionMessage Rough;
        internal OfferStage Stage;
        internal bool Removed;
        internal int Most;

        internal Action<BaseRequest> Send;
        internal Action<string> Ask;
        internal Action<string, bool> End;
        internal Func<string, string> Read = text => text;

        private readonly HashSet<int> _pending = new HashSet<int>();
        private readonly Dictionary<int, BagEntry> _found = new Dictionary<int, BagEntry>();
        private Dictionary<int, BagEntry> _before = new Dictionary<int, BagEntry>();
        private bool _wide;
        private bool _narrow;
        private int _entry;
        private int _entryTab;
        private int _stock;
        private int _placed;
        private readonly Queue<int> _rates = new Queue<int>();
        private float _since;

        internal void Start(OfferTerms now)
        {
            Now = now;
            LookAtBag();
        }

        private void LookAtBag()
        {
            _wide = false;
            AskTabs();
        }

        private void AskTabs()
        {
            _pending.Clear();
            _found.Clear();
            Go(OfferStage.Tabs, new GetThingsTabsRequest(Shelf));
        }

        internal void OnTabs(ThingTypeTabsResponseMessage reply)
        {
            if (Stage != OfferStage.Tabs || reply == null || reply.WindowId != Shelf) return;
            int known;
            TabOf.TryGetValue(Subtype, out known);
            var tabs = Pick(reply.TabIds, _wide ? 0 : known, _wide);
            _narrow = reply.TabIds != null && tabs.Count < reply.TabIds.Count;
            if (tabs.Count == 0) { Listed(); return; }
            foreach (int tab in tabs) _pending.Add(tab);
            Turn(OfferStage.Bag);
            foreach (int tab in tabs) Send(new GetTabContentRequest(tab, Shelf));
        }

        internal static List<int> Pick(List<int> tabs, int known, bool wide)
        {
            var picked = new List<int>();
            if (tabs == null) return picked;
            if (!wide)
            {
                if (known != 0 && tabs.Contains(known)) { picked.Add(known); return picked; }
                if (tabs.Contains(AllTab)) { picked.Add(AllTab); return picked; }
            }
            foreach (int tab in tabs)
                if (!picked.Contains(tab)) picked.Add(tab);
            return picked;
        }

        internal void OnBag(ThingTabInventoryResponseMessage reply)
        {
            if (Stage != OfferStage.Bag || reply == null || reply.WindowId != Shelf || !_pending.Remove(reply.TabNumber)) return;
            if (reply.Things != null)
                foreach (var thing in reply.Things)
                {
                    if (thing == null) continue;
                    if (reply.TabNumber != AllTab) TabOf[thing.SubType] = reply.TabNumber;
                    if (thing.ThingId != Thing || thing.Inventories == null) continue;
                    foreach (var pack in thing.Inventories)
                    {
                        if (pack == null || pack.Quantity <= 0) continue;
                        if (_found.ContainsKey(pack.InventoryId) && reply.TabNumber == AllTab) continue;
                        _found[pack.InventoryId] = new BagEntry { Id = pack.InventoryId, Quantity = pack.Quantity, Tab = reply.TabNumber };
                    }
                }
            if (_pending.Count == 0) Listed();
        }

        private void Listed()
        {
            if (!Removed)
            {
                _before = new Dictionary<int, BagEntry>(_found);
                Most = Now.Quantity;
                if (!Durable)
                    foreach (var pack in _before.Values) Most += pack.Quantity;
                if (Rough == null)
                {
                    if (!Durable)
                        foreach (int pack in _before.Keys) { _rates.Enqueue(pack); break; }
                    _rates.Enqueue(Offer);
                }
                NextRate();
                return;
            }
            var back = Back(_before, _found, Now.Quantity);
            if (back == null)
            {
                if (_narrow && !_wide) { _wide = true; AskTabs(); return; }
                Finish(Lang.T("Вещь снята с продажи, но в сумке её не видно. Выстави её заново сам"), false);
                return;
            }
            _entry = back.Value.Id;
            _entryTab = back.Value.Tab;
            _stock = back.Value.Quantity;
            Go(OfferStage.Limits, new GetMarketPriceRestrictionRequest(_entry));
        }

        private void NextRate()
        {
            if (Rough == null && _rates.Count > 0)
            {
                Go(OfferStage.Rates, new GetMarketPriceRestrictionRequest(_rates.Dequeue()));
                return;
            }
            if (Rough != null) Rough = new MarketPriceRestrictionMessage(Most, Rough.MinPrice, Rough.CurrentPrice, Rough.MaxPrice);
            Turn(OfferStage.Ask);
            Ask(null);
        }

        private bool Sound(MarketPriceRestrictionMessage reply)
        {
            float talls = reply.MaxPrice?.Talls ?? 0f, gold = reply.MaxPrice?.Gold ?? 0f;
            return (talls > 0f || gold > 0f) && (Now.Gold <= 0f || ForGold(reply));
        }

        internal static BagEntry? Back(Dictionary<int, BagEntry> before, Dictionary<int, BagEntry> after, int quantity)
        {
            BagEntry? best = null;
            int gained = 0;
            foreach (var pack in after.Values)
            {
                BagEntry was;
                int more = pack.Quantity - (before.TryGetValue(pack.Id, out was) ? was.Quantity : 0);
                if (more <= 0) continue;
                if (more == quantity) return pack;
                if (best != null && more <= gained) continue;
                best = pack;
                gained = more;
            }
            return best;
        }

        internal void Agree(OfferTerms terms)
        {
            terms.Single &= terms.Quantity > 1;
            if (Stage == OfferStage.Ask)
            {
                if (terms.Same(Now)) { Finish(Lang.T("Условия те же, предложение осталось прежним"), false); return; }
                string wrong = terms.Talls <= 0f && terms.Gold <= 0f ? Lang.T("Цена не указана") : Rough != null ? Refusal(terms, Rough) : null;
                if (wrong != null) { Finish(Lang.F("{0}. Предложение осталось прежним", wrong), false); return; }
                Want = terms;
                Go(OfferStage.Remove, new ContextActionRequest(Offer, RemoveFromSale, Mine, OfferTab, null));
                return;
            }
            if (Stage != OfferStage.Fix) return;
            Want = terms;
            Check();
        }

        internal void Cancel()
        {
            if (Stage == OfferStage.Ask) Finish(null, false);
            else if (Stage == OfferStage.Fix) Finish(Lang.T("Вещь снята с продажи и лежит в сумке"), false);
        }

        internal void OnAction(ThingContextActionResponseMessage reply)
        {
            if (reply == null) return;
            if (Stage == OfferStage.Remove && reply.Id == Offer && reply.ButtonId == RemoveFromSale && reply.WindowId == Mine)
            {
                if (!reply.Success) { Finish(Refused(reply.ErrorMessage), false); return; }
                Removed = true;
                LookAtBag();
                return;
            }
            if (Stage != OfferStage.Put || reply.Id != _entry || reply.ButtonId != PutOnMarket || reply.WindowId != Shelf) return;
            if (reply.Success)
            {
                _placed++;
                if (_placed >= Want.Count) { Finish(Lang.F("Предложение изменено: {0}", Want.Text()), true); return; }
                if (Left(reply) != 0) { Put(); return; }
                Finish(Lang.F("Вещи кончились, выставлено лотов: {0} из {1}", _placed, Want.Count), true);
                return;
            }
            if (_placed > 0)
            {
                Finish(Lang.F("Выставлено лотов: {0} из {1}, остальное в сумке. {2}", _placed, Want.Count, Refused(reply.ErrorMessage)), true);
                return;
            }
            Turn(OfferStage.Fix);
            Ask(Refused(reply.ErrorMessage));
        }

        private int Left(ThingContextActionResponseMessage reply)
        {
            if (reply.ChangesInTab != null)
                foreach (var change in reply.ChangesInTab)
                    if (change != null && change.Id == _entry) return change.Quantity;
            return -1;
        }

        private void Put() =>
            Go(OfferStage.Put, new ContextActionRequest(_entry, PutOnMarket, Shelf, _entryTab, Want.Quantity, Want.Talls, Want.Gold, Want.Single, 0));

        private string Refused(string error)
        {
            string text = string.IsNullOrEmpty(error) ? null : Read(error);
            return string.IsNullOrEmpty(text) ? Lang.T("Сервер отказал") : text;
        }

        internal void OnLimits(MarketPriceRestrictionMessage reply)
        {
            if (reply == null) return;
            if (Stage == OfferStage.Rates)
            {
                if (Sound(reply)) Rough = reply;
                NextRate();
                return;
            }
            if (Stage != OfferStage.Limits) return;
            Limits = reply;
            Most = Math.Max(1, reply.MaxQuantity);
            Check();
        }

        private void Check()
        {
            string wrong = Refusal(Want, Limits)
                ?? (Want.Quantity * Want.Count > _stock ? Lang.F("В сумке {0} шт., на столько лотов не хватит", _stock) : null);
            if (wrong != null)
            {
                Turn(OfferStage.Fix);
                Ask(wrong);
                return;
            }
            Put();
        }

        internal static string Refusal(OfferTerms want, MarketPriceRestrictionMessage limits)
        {
            if (want.Talls <= 0f && want.Gold <= 0f) return Lang.T("Цена не указана");
            if (want.Quantity < 1 || want.Quantity > limits.MaxQuantity)
                return Lang.F("Одним предложением можно выставить не больше {0} шт.", limits.MaxQuantity);
            int lot = want.Single ? want.Quantity : 1;
            float low = (limits.MinPrice?.Talls ?? 0f) * lot, high = Highest(limits.MaxPrice?.Talls) * lot;
            if (!Within(want.Talls, low, high))
                return Lang.F("Цена в таллах должна быть от {0} до {1}", OfferTerms.Amount(low), OfferTerms.Amount(high));
            if (!ForGold(limits)) return want.Gold > 0f ? Lang.T("Эту вещь нельзя продавать за золото") : null;
            low = (limits.MinPrice?.Gold ?? 0f) * lot;
            high = Highest(limits.MaxPrice?.Gold) * lot;
            if (!Within(want.Gold, low, high))
                return Lang.F("Цена в золоте должна быть от {0} до {1}", OfferTerms.Amount(low), OfferTerms.Amount(high));
            return null;
        }

        internal static bool ForGold(MarketPriceRestrictionMessage limits) => !Mathf.Approximately(limits.MaxPrice?.Gold ?? 0f, 0f);

        private static float Highest(float? limit) => !limit.HasValue ? 0f : limit.Value > 0f ? limit.Value : 999f;

        private static bool Within(float price, float low, float high) =>
            Math.Round(price, 2) >= Math.Round(low, 2) - 0.005 && Math.Round(price, 2) <= Math.Round(high, 2) + 0.005;

        internal void Tick(float now)
        {
            if (Stage == OfferStage.Over || Stage == OfferStage.Ask || Stage == OfferStage.Fix) return;
            if (now - _since < (Stage == OfferStage.Rates ? RatePatience : Patience)) return;
            if (Stage == OfferStage.Rates) { NextRate(); return; }
            Lost();
        }

        internal void Lost()
        {
            if (Stage == OfferStage.Remove || Stage == OfferStage.Put) Finish(Lang.T("Сервер не ответил. Проверь вещь в «Моих предложениях» и в сумке"), false);
            else if (Removed) Finish(Lang.T("Вещь снята с продажи и лежит в сумке: выставить её заново не вышло"), false);
            else Finish(Lang.T("Сервер не ответил, предложение осталось прежним"), false);
        }

        private void Go(OfferStage stage, BaseRequest request)
        {
            Turn(stage);
            Send(request);
        }

        private void Turn(OfferStage stage)
        {
            Stage = stage;
            _since = Time.unscaledTime;
            Journal.Trace("[offer] " + Offer + " of " + Thing + ": " + stage + (Removed ? ", off the market" : ""));
        }

        private void Finish(string text, bool done)
        {
            if (Stage == OfferStage.Over) return;
            bool sent = Stage == OfferStage.Remove;
            Turn(OfferStage.Over);
            End(text, done || Removed || sent);
        }
    }
}
