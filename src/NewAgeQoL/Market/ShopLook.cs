using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Transport.Messages.Responses.Things.Actions;
using Transport.Messages.Responses.Things.Shop;
using Transport.Messages.Responses.Things.Thingtabs;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class ShopLook
    {
        private const short TabsReply = 359;
        private const short ContentReply = 378;
        private static readonly int Window = (int)EThingContextWindow.DEFAULT_WINDOW_BY_LOCATION;
        private static readonly MethodInfo Act = AccessTools.Method(typeof(HintResolverContext), "OnThingHintDialogAction");
        private static readonly HashSet<int> Pending = new HashSet<int>();
        private static readonly Dictionary<long, KeyValuePair<int, ShopItemMessage>> Known = new Dictionary<long, KeyValuePair<int, ShopItemMessage>>();

        private static int _thing;
        private static string _name;
        private static bool _calc;
        private static bool _listed;
        private static float _askedAt;
        private static bool _bound;
        private static bool _under;
        private static float _hintAt;
        private static HintResolverContext _resolver;
        private static IDialog _dialog;

        internal static bool Open => _dialog != null || _under;

        internal static void Show(int thing, string name, bool calc)
        {
            if (thing <= 0 || Open) return;
            if (_thing != 0 && Time.unscaledTime < _askedAt + 8f) return;
            try
            {
                var nc = NetworkConnection.Instance;
                if (nc == null || !nc.IsConnected()) return;
                _thing = thing;
                _name = name;
                _calc = calc;
                KeyValuePair<int, ShopItemMessage> seen;
                if (Known.TryGetValue(Key(thing), out seen))
                {
                    Journal.Trace("[shop look] " + thing + " remembered in shop tab " + seen.Key);
                    Found(seen.Value, seen.Key);
                    return;
                }
                Bind(true);
                _listed = false;
                Pending.Clear();
                _askedAt = Time.unscaledTime;
                nc.SendRequest(new GetThingsTabsRequest(Window));
                Journal.Trace("[shop look] looking for " + thing + " in the shop here");
            }
            catch (Exception e) { Journal.Fault("[shop look] ask " + thing + ": " + e.Message); Stop(); }
        }

        private static int Here()
        {
            try { return DependencyContainer.GetContainer()?.Resolve<IUserData>()?.CurrentLocationId ?? 0; }
            catch (Exception e) { Journal.Caught("[shop look] location id: " + e.Message); return 0; }
        }

        private static long Key(int thing) => ((long)Here() << 32) | (uint)thing;

        private static bool Ours(int window)
        {
            return window == Window || window == Here();
        }

        private static void Bind(bool on)
        {
            if (on == _bound) return;
            var nc = NetworkConnection.Instance;
            if (nc == null) return;
            if (on)
            {
                nc.AddMessageListener(TabsReply, OnTabs);
                nc.AddMessageListener(ContentReply, OnContent);
            }
            else
            {
                nc.RemoveMessageListener(TabsReply, OnTabs);
                nc.RemoveMessageListener(ContentReply, OnContent);
            }
            _bound = on;
        }

        private static void OnTabs(object m)
        {
            try
            {
                var msg = m as ThingTypeTabsResponseMessage;
                if (_thing == 0 || _listed || msg == null || !Ours(msg.WindowId)) return;
                _listed = true;
                if (msg.TabIds != null) foreach (int tab in msg.TabIds) Pending.Add(tab);
                Journal.Trace("[shop look] shop tabs: " + Pending.Count);
                if (Pending.Count == 0) { Miss(); return; }
                _askedAt = Time.unscaledTime;
                var nc = NetworkConnection.Instance;
                foreach (int tab in Pending) nc?.SendRequest(new GetTabContentRequest(tab, Window));
            }
            catch (Exception e) { Journal.Fault("[shop look] tabs: " + e.Message); Stop(); }
        }

        private static void OnContent(object m)
        {
            try
            {
                var msg = m as ShopTabContentResponseMessage;
                if (msg == null || !Ours(msg.WindowId)) return;
                int tab = msg.TabId.GetValueOrDefault();
                if (msg.Items != null)
                    foreach (var item in msg.Items)
                        if (item != null && item.ThingInfo != null && item.ThingInfo.ThingId > 0)
                            Known[Key(item.ThingInfo.ThingId)] = new KeyValuePair<int, ShopItemMessage>(tab, item);
                if (_thing == 0 || !Pending.Remove(tab)) return;
                KeyValuePair<int, ShopItemMessage> seen;
                if (Known.TryGetValue(Key(_thing), out seen)) { Found(seen.Value, seen.Key); return; }
                if (Pending.Count == 0) Miss();
            }
            catch (Exception e) { Journal.Fault("[shop look] tab content: " + e.Message); Stop(); }
        }

        private static void Found(ShopItemMessage item, int tab)
        {
            int thing = _thing;
            Stop();
            var hints = DependencyContainer.GetContainer()?.Resolve<ThingHintController>();
            if (hints == null || Act == null) return;
            _resolver = new HintResolverContext(EThingContextWindow.DEFAULT_WINDOW_BY_LOCATION);
            _resolver.OnThingHintActionSuccess += Bought;
            var act = (ThingHintDialogActionHandler)Delegate.CreateDelegate(typeof(ThingHintDialogActionHandler), _resolver, Act);
            if (_calc && CraftCalc.IsOpen) { CraftCalc.Under(true); _under = true; }
            _hintAt = Time.unscaledTime;
            hints.ShowThingHint(item.ShopItemId ?? thing, EThingContextWindow.DEFAULT_WINDOW_BY_LOCATION, tab, item.Price, act, dialog =>
            {
                _dialog = dialog;
                if (dialog != null) dialog.OnDialogDestroy += Closed;
            });
            Journal.Trace("[shop look] " + thing + " found in shop tab " + tab);
        }

        private static void Miss()
        {
            Journal.Trace("[shop look] " + _thing + " is not sold here");
            Notice.Show(Lang.F("В этом магазине нет: {0}", _name ?? ""), 4f);
            Stop();
        }

        private static void Stop()
        {
            _thing = 0;
            _listed = false;
            Pending.Clear();
            Bind(false);
        }

        private static void Bought(EThingActionButton button, ThingContextActionResponseMessage reply)
        {
            if (button == EThingActionButton.BUY) Notice.Show(Lang.T("Куплено"), 3f);
        }

        private static void Closed()
        {
            Journal.Trace("[shop look] buy window closed");
            Release();
        }

        internal static void Tick()
        {
            if (_thing != 0 && Time.unscaledTime > _askedAt + 8f)
            {
                Journal.Trace("[shop look] shop did not answer");
                Notice.Show(Lang.T("Магазин не ответил. Нажми ещё раз"), 4f);
                Stop();
            }
            if (_dialog != null && (_dialog as UnityEngine.Object == null || !_dialog.gameObject.activeInHierarchy)) Release();
            else if (_dialog == null && _under && Time.unscaledTime > _hintAt + 8f) Release();
        }

        internal static void Drop()
        {
            Stop();
            if (_dialog != null)
            {
                try { _dialog.Close(); }
                catch (Exception e) { Journal.Caught("[shop look] closing buy window: " + e.Message); }
            }
            Release();
        }

        private static void Release()
        {
            if (_dialog != null) _dialog.OnDialogDestroy -= Closed;
            _dialog = null;
            if (_under) CraftCalc.Under(false);
            _under = false;
            if (_resolver != null)
            {
                _resolver.OnThingHintActionSuccess -= Bought;
                _resolver = null;
            }
        }
    }
}
