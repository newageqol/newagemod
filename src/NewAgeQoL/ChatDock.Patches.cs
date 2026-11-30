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
    [HarmonyPatch(typeof(BottomPanel), "AddButton")]
    public static class ChatDockBottomButtonPatch
    {
        private static void Postfix(BottomPanel __instance) => ChatDock.ButtonAdded(__instance);
    }

    [HarmonyPatch(typeof(ChatController), "ChatMessageReceived")]
    public static class ChatDockFeedPatch
    {
        private static void Postfix(ChatResponseMessage message)
        {
            try { ChatDock.Feed(message); }
            catch (Exception e) { Plugin.Caught("[dock] receive: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(ChatImpl), "Clear")]
    public static class ChatDockClearPatch
    {
        private static void Postfix()
        {
            try { ChatDock.Wipe(); }
            catch (Exception e) { Plugin.Caught("[dock] reset: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(LeftBottomMenuController), "OnChatButtonClicked")]
    public static class ChatDockMenuButtonPatch
    {
        private static bool Prefix()
        {
            if (!ChatDock.Active) return true;
            ChatDock.Focus();
            return false;
        }
    }

    [HarmonyPatch(typeof(ChatWindowController), "RestoreChat")]
    public static class ChatDockRestorePatch
    {
        private static bool Prefix()
        {
            return !ChatDock.Active;
        }
    }

    [HarmonyPatch(typeof(ChatWindowController), "SetMessageRecipient")]
    public static class ChatDockWindowRecipientPatch
    {
        private static bool Prefix(UserContextMenuData contextMenuData)
        {
            if (!ChatDock.Active) return true;
            ChatDock.Recipient(contextMenuData);
            return false;
        }
    }

    [HarmonyPatch(typeof(UserContextMenuController), "SetMessageRecipient")]
    public static class ChatDockMenuRecipientPatch
    {
        private static bool Prefix(UserContextMenuData obj)
        {
            if (!ChatDock.Active) return true;
            ChatDock.Recipient(obj);
            return false;
        }
    }

    [HarmonyPatch(typeof(SpyglassContextMenuResolver), "SendPrivate")]
    public static class ChatDockSpyglassPatch
    {
        private static bool Prefix(object contextMenuData)
        {
            if (!ChatDock.Active) return true;
            ChatDock.Recipient(contextMenuData as UserContextMenuData);
            return false;
        }
    }

    [HarmonyPatch(typeof(ContextMenu), "OnItemsReady")]
    internal static class ChatDockMenuPatch
    {
        private static void Postfix() => ChatDock.Dressed();
    }

    [HarmonyPatch(typeof(ContextMenu), "OnDestroy")]
    internal static class ChatDockMenuGonePatch
    {
        private static void Postfix(ContextMenu __instance)
        {
            try
            {
                var slot = AccessTools.Field(typeof(ContextMenu), "_currentInstance");
                if (slot == null || slot.GetValue(null) != null) return;
                foreach (var menu in UnityEngine.Object.FindObjectsOfType<ContextMenu>())
                    if (menu != null && menu != __instance) { slot.SetValue(null, menu); break; }
            }
            catch (Exception e) { Plugin.Caught("[dock] menu tracking: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(TextClickHandler), "HandleMenu")]
    internal static class ChatDockLineMenuPatch
    {
        private static bool Prefix(TextClickHandler __instance)
        {
            try
            {
                if (!ChatDock.Active) return true;
                var area = ChatDock.Area;
                if (area == null || !__instance.transform.IsChildOf(area)) return true;
                ChatDock.NameMenu(__instance);
                return false;
            }
            catch (Exception e) { Plugin.Caught("[dock] right click in chat: " + e.Message); return true; }
        }
    }

    [HarmonyPatch(typeof(InputField), "OnFocus")]
    internal static class ChatDockNoSelectPatch
    {
        private static bool Prefix(InputField __instance)
        {
            try
            {
                if (!ChatDock.Ours(__instance)) return true;
                __instance.MoveTextEnd(false);
                return false;
            }
            catch (Exception e) { Plugin.Caught("[dock] selection on focus: " + e.Message); return true; }
        }
    }

    [HarmonyPatch(typeof(ChatPanelContent), "ConcatenateLines")]
    internal static class ChatDockWindowPatch
    {
        private static bool Prefix(ChatPanelContent __instance, ref string __result)
        {
            string text;
            try { text = ChatDock.Lines(__instance); }
            catch (Exception e) { Plugin.Caught("[dock] lines on screen: " + e.Message); return true; }
            if (text == null) return true;
            __result = text;
            return false;
        }
    }

    [HarmonyPatch(typeof(ChatContentHolder), "AddMessage")]
    internal static class ChatDockRoomPatch
    {
        private static readonly AccessTools.FieldRef<ChatContentHolder, List<ITextScrollerContent>> Lines =
            AccessTools.FieldRefAccess<ChatContentHolder, List<ITextScrollerContent>>("_content");
        private static readonly System.Reflection.FieldInfo Added = AccessTools.Field(typeof(ChatContentHolder), "MessageAddedEvent");
        private static readonly System.Reflection.MethodInfo Fire = AccessTools.Method(typeof(ChatContentHolder), "FireContentLinkClick");

        private static bool Prefix(ChatContentHolder __instance, ChatResponseMessage resp)
        {
            if (!ChatDock.Roomy(__instance)) return true;
            ChatContent made;
            try
            {
                var user = DependencyContainer.GetContainer().Resolve<IUserData>();
                if (user == null || !user.LoggedIn || user.UserInfo == null) return false;
                var click = (Action<IChatLinkData>)Delegate.CreateDelegate(typeof(Action<IChatLinkData>), __instance, Fire);
                made = new ChatContent(resp, click);
            }
            catch (Exception e) { Plugin.Caught("[dock] long feed: " + e.Message); return true; }
            var lines = Lines(__instance);
            lines.Add(made);
            while (lines.Count > ChatDock.Keep) lines.RemoveAt(0);
            (Added?.GetValue(__instance) as Action)?.Invoke();
            return false;
        }
    }

    [HarmonyPatch(typeof(UserIndicators), "Assign")]
    internal static class ChatDockChargesPatch
    {
        private static int _said = -1;

        private static void Postfix(UserIndicators __instance, UserIndicatorsMessage message)
        {
            try
            {
                if (__instance == null || message == null || message.MaxCharges <= 0) return;
                if (__instance.MaxExpower != message.MaxCharges) __instance.MaxExpower = message.MaxCharges;
                if (_said == message.MaxCharges) return;
                _said = message.MaxCharges;
                Plugin.Trace("[dock] charge limit from server: " + message.MaxCharges + ", now " + message.CurrentCharges);
            }
            catch (Exception e) { Plugin.Caught("[dock] charge limit: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(SceneLoader), "OnMapResponse")]
    internal static class ChatDockMapPatch
    {
        private static readonly System.Text.RegularExpressions.Regex MapRe =
            new System.Text.RegularExpressions.Regex("<Map\\b[^>]*>");

        private static void Postfix(object msg)
        {
            try
            {
                var xml = (msg as Transport.Messages.Responses.Locations.LocationResponseMessage)?.LocationXml;
                string head = null;
                if (!string.IsNullOrEmpty(xml))
                {
                    var hit = MapRe.Match(xml);
                    if (hit.Success) head = hit.Value;
                }
                ChatDock.Moved(Number(head, "id"), Number(head, "mapType"));
                Dozen.Moved(Number(head, "id"), Number(head, "mapType"));
            }
            catch (Exception e) { Plugin.Caught("[dock] location change: " + e.Message); }
        }

        private static int Number(string head, string name)
        {
            if (head == null) return -1;
            var hit = System.Text.RegularExpressions.Regex.Match(head, "\\b" + name + "\\s*=\\s*\"(-?\\d+)\"");
            int value;
            return hit.Success && int.TryParse(hit.Groups[1].Value, out value) ? value : -1;
        }
    }
}
