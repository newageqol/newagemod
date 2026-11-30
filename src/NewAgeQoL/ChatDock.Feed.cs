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
        private sealed class Posted
        {
            internal string Text;
            internal float At;
        }

        private static void Note(string text)
        {
            float now = Time.unscaledTime;
            for (int i = Sent.Count - 1; i >= 0; i--)
                if (now - Sent[i].At > 30f) Sent.RemoveAt(i);
            Sent.Add(new Posted { Text = text, At = now });
        }

        private static bool Gone(ChatResponseMessage message)
        {
            try
            {
                var kind = (EChatMessageType)message.Type;
                if (kind == EChatMessageType.MSG_PRIVATE || kind == EChatMessageType.MSG_OFFLINE) return false;
                string mine = ChatHighlight.Login();
                if (string.IsNullOrEmpty(mine) || !string.Equals(message.Sender, mine, StringComparison.Ordinal)) return false;

                string text = message.Text ?? "";
                int at = -1;
                for (int i = Sent.Count - 1; i >= 0; i--)
                    if (Sent[i].Text == text) { at = i; break; }
                if (at < 0) return false;
                Sent.RemoveAt(at);

                bool named = message.ReceiverId.HasValue && !string.IsNullOrEmpty(message.Receiver);
                Plugin.Trace("[dock] my message came back: type " + message.Type
                    + ", recipient " + (message.ReceiverId.HasValue ? message.ReceiverId.Value.ToString() : "none")
                    + " '" + (message.Receiver ?? "") + "'");
                if (named) return false;
                Plugin.Trace("[dock] recipient not visible - drawing empty brackets");
                return true;
            }
            catch (Exception e) { Plugin.Caught("[dock] recipient: " + e.Message); }
            return false;
        }

        internal static void Feed(ChatResponseMessage message)
        {
            try
            {
                if (message == null) return;
                if (GameSettings.Instance != null && GameSettings.Instance.IsIgnored(message.Sender)) return;
                if (Sent.Count > 0 && Gone(message)) Lost.Add(message);
                if (Time.unscaledTime < _twinsUntil && (EChatMessageType)message.Type != EChatMessageType.MSG_SYSTEM)
                {
                    if (Twin(message))
                    {
                        Plugin.Trace("[dock] repeated message after entering the map from '" + (message.Sender ?? "?") + "' - skipping");
                        return;
                    }
                    if (Wiped.Contains(Key(message)))
                    {
                        Plugin.Trace("[dock] server sent a message wiped by the button from '" + (message.Sender ?? "?") + "' - not showing");
                        return;
                    }
                }
                var kind = (EChatMessageType)message.Type;
                if (kind == EChatMessageType.MSG_SYSTEM)
                {
                    Log(message);
                    if (_view != null && _tab == 1 && !ChatStay.Held) _bottomAt = Time.unscaledTime + 0.4f;
                    return;
                }
                if (Time.unscaledTime < _tailUntil) { (Loud(kind) || Personal(kind) ? Tail : Line).Add(message); _redo = true; }
                else
                {
                    if (Tail.Count > 0) { Flush(); _redo = true; }
                    Line.Add(message);
                    if (!_redo) Fresh.Add(message);
                }
                Trim();
                _flushAt = Time.unscaledTime + 0.05f;
                if (kind == EChatMessageType.MSG_TEAM && Plugin.CfgVerbose != null && Plugin.CfgVerbose.Value)
                    Plugin.Trace("[dock] team message from '" + (message.Sender ?? "?") + "' received, open tab "
                        + (_tab == 0 ? "'Chat'" : "'System'"));
                if (Loud(kind))
                {
                    if (_tab == 0)
                    {
                        _urgent = true;
                        _bottomAt = Time.unscaledTime + 0.6f;
                    }
                    else if (!_unread)
                    {
                        _unread = true;
                        TabMark();
                        Plugin.Trace("[dock] 'Chat' tab marked: a message arrived while 'System' is open");
                    }
                }
            }
            catch (Exception e) { Plugin.Caught("[dock] message: " + e.Message); }
        }

        internal static ChatContentHolder Board()
        {
            return _seek.Length > 0 ? Found : Battle;
        }

        private static bool Hit(ChatResponseMessage message)
        {
            string text = message != null ? message.Text : null;
            if (string.IsNullOrEmpty(text)) return false;
            return Paints2.Replace(text, "").IndexOf(_seek, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Put(ChatContentHolder holder, ChatResponseMessage message)
        {
            var had = Last(holder);
            holder.AddMessage(message);
            var line = Last(holder);
            if (line != null && !ReferenceEquals(line, had))
                Repaint(line, Tint((EChatMessageType)message.Type), false, Lost.Contains(message));
        }

        private static void Sift()
        {
            Quiet(Found, () =>
            {
                Found.Clear();
                if (_seek.Length > 0)
                    foreach (var message in Sys)
                        if (Hit(message)) Put(Found, message);
            });
            if (_view != null && _tab == 1)
            {
                _view.SetChatContent(Board());
                _bottomAt = Time.unscaledTime + 0.3f;
            }
        }

        private static void Seeking(string text)
        {
            try
            {
                string clean = Flat(text ?? "").Trim();
                if (clean == _seek) return;
                _seek = clean;
                Sift();
            }
            catch (Exception e) { Plugin.Caught("[dock] search: " + e.Message); }
        }

        private static void SeekOpen()
        {
            if (_seekGo == null) return;
            bool show = !_seekGo.activeSelf;
            _seekGo.SetActive(show);
            if (_seekField != null)
            {
                _seekField.text = "";
                if (show) _seekField.ActivateInputField();
            }
            SeekPaint();
            Plugin.Trace(show ? "[dock] system line search opened, lines to search " + Sys.Count
                              : "[dock] system line search collapsed");
        }

        private static void SeekPaint()
        {
            if (_seekLabel == null) return;
            bool open = _seekGo != null && _seekGo.activeSelf;
            _seekLabel.color = open ? WardrobeLook.OnAccent : WardrobeLook.Label;
            var back = _seekButton != null ? _seekButton.GetComponent<Image>() : null;
            if (back != null) back.color = open ? WardrobeLook.Accent : WardrobeLook.Tab;
        }

        private static void SeekShow(bool system)
        {
            if (_seekButton != null) _seekButton.gameObject.SetActive(system);
            if (system || _seekGo == null) { SeekPaint(); return; }
            _seekGo.SetActive(false);
            if (_seekField != null) _seekField.text = "";
            _seek = "";
            Found.Clear();
            SeekPaint();
        }

        private sealed class Logged
        {
            internal ChatResponseMessage Message;
            internal float At;
        }

        private static void Log(ChatResponseMessage message)
        {
            Put(Battle, message);
            Sys.Add(message);
            while (Sys.Count > Keep) Sys.RemoveAt(0);
            if (_seek.Length > 0 && Hit(message)) Put(Found, message);
            float now = Time.unscaledTime;
            Trail.Add(new Logged { Message = message, At = now });
            int stale = 0;
            while (stale < Trail.Count && now - Trail[stale].At > 30f) stale++;
            if (stale > 0) Trail.RemoveRange(0, stale);
        }

        private static void Restart()
        {
            float now = Time.unscaledTime;
            var kept = new List<ChatResponseMessage>();
            foreach (var line in Trail)
                if (now - line.At <= 5f) kept.Add(line.Message);
            Trail.Clear();
            Battle.Clear();
            Sys.Clear();
            Found.Clear();
            foreach (var message in kept) Log(message);
            Plugin.Trace("[dock] new fight - previous combat log removed, start of the new one kept: lines " + kept.Count);
        }

        internal static void Moved(int map, int type)
        {
            if (type == 1)
            {
                if (_mapType == 2 && !_stashed)
                {
                    _stashed = true;
                    _worldMap = _mapId;
                    World.Clear();
                    World.AddRange(Line);
                    World.AddRange(Tail);
                    Plugin.Trace("[dock] fight from the world map - chat of map " + _worldMap + " put aside until exit: lines " + World.Count);
                }
                Carry();
                _sceneDue = true;
                if (_stashed) _twinsUntil = Time.unscaledTime + 5f;
            }
            else if (_stashed && map > 0)
            {
                _stashed = false;
                if (type == 2 && map == _worldMap) Unstash();
                else
                {
                    Plugin.Trace("[dock] after the fight a different world map " + map + " (before the fight " + _worldMap + ") - deferred chat not needed");
                    Wiped.Clear();
                    Carry();
                    _sceneDue = true;
                }
                World.Clear();
                _worldMap = -1;
            }
            else if (type == 2 && _mapType == 2 && map > 0 && map == _mapId)
            {
                _twinsUntil = Time.unscaledTime + 5f;
                Plugin.Trace("[dock] world map " + map + " again - keeping general chat");
            }
            else
            {
                bool again = map < 0 && _sceneDue;
                if (!again) Wiped.Clear();
                Carry(again);
                _sceneDue = map > 0;
            }
            if (map > 0 && type != 1)
            {
                _mapId = map;
                _mapType = type;
            }
            Fresh.Clear();
            _redo = true;
            _flushAt = 0f;
        }

        private static void Unstash()
        {
            var had = new HashSet<ChatResponseMessage>(World);
            var fresh = new List<ChatResponseMessage>();
            foreach (var message in Line)
                if (message != null && !had.Contains(message) && Kept((EChatMessageType)message.Type)) fresh.Add(message);
            foreach (var message in Tail)
                if (message != null && !had.Contains(message) && Kept((EChatMessageType)message.Type)) fresh.Add(message);
            Line.Clear();
            Tail.Clear();
            Line.AddRange(World);
            Tail.AddRange(fresh);
            Trim();
            _tailUntil = Time.unscaledTime + 2f;
            _twinsUntil = Time.unscaledTime + 5f;
            Plugin.Trace("[dock] returned from the fight to map " + _mapId + " - map chat restored: lines " + World.Count
                + ", kept private and other lines from the fight " + fresh.Count);
        }

        private static bool Twin(ChatResponseMessage message)
        {
            foreach (var one in Line) if (Same(one, message)) return true;
            foreach (var one in Tail) if (Same(one, message)) return true;
            foreach (var one in World) if (Same(one, message)) return true;
            return false;
        }

        private static string Key(ChatResponseMessage m)
        {
            return m.Type + "|" + m.SenderId + "|" + (m.ReceiverId.HasValue ? m.ReceiverId.Value.ToString() : "") + "|" + m.Time + "|" + m.Text;
        }

        private static void Forget(List<ChatResponseMessage> batch)
        {
            foreach (var message in batch)
                if (message != null && (EChatMessageType)message.Type != EChatMessageType.MSG_SYSTEM) Wiped.Add(Key(message));
        }

        private static bool Same(ChatResponseMessage a, ChatResponseMessage b)
        {
            return a != null && b != null && a.Type == b.Type && a.SenderId == b.SenderId
                && a.ReceiverId == b.ReceiverId && a.Time == b.Time && a.Text == b.Text;
        }

        private static void Render()
        {
            _flushAt = Time.unscaledTime + 0.05f;
            if (_redo)
            {
                Fresh.Clear();
                _redo = false;
                Rebuild();
                return;
            }
            try
            {
                var hook = AccessTools.Field(typeof(ChatContentHolder), "MessageAddedEvent");
                object saved = hook?.GetValue(Talk);
                if (hook != null) hook.SetValue(Talk, null);
                try { Pour(Fresh); }
                finally { if (hook != null) hook.SetValue(Talk, saved); }
                Fresh.Clear();
                if (_view != null && _tab == 0)
                {
                    AccessTools.Method(typeof(ChatPanelContent), "OnChatChanged")?.Invoke(_view, null);
                    if (!ChatStay.Held) _bottomAt = Time.unscaledTime + 0.4f;
                }
            }
            catch (Exception e) { Plugin.Caught("[dock] append to feed: " + e.Message); Fresh.Clear(); _redo = true; }
        }

        private static void Rebuild()
        {
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var hook = AccessTools.Field(typeof(ChatContentHolder), "MessageAddedEvent");
                object saved = hook?.GetValue(Talk);
                if (hook != null) hook.SetValue(Talk, null);
                try
                {
                    Talk.Clear();
                    Pour(Line);
                    Pour(Tail);
                }
                finally { if (hook != null) hook.SetValue(Talk, saved); }
                long pourMs = clock.ElapsedMilliseconds, drawMs = -1, fitMs = -1;

                if (_view != null && _tab == 0)
                {
                    AccessTools.Method(typeof(ChatPanelContent), "OnChatChanged")?.Invoke(_view, null);
                    drawMs = clock.ElapsedMilliseconds;
                    if (_snapDown)
                    {
                        _snapDown = false;
                        Canvas.ForceUpdateCanvases();
                        ChatStay.ToBottom(ChatStay.Of(_view));
                        fitMs = clock.ElapsedMilliseconds;
                    }
                    if (!ChatStay.Held) _bottomAt = Time.unscaledTime + 0.4f;
                }
                if (clock.ElapsedMilliseconds >= 30)
                    Plugin.Log.LogInfo("[dock] feed rebuilt in " + clock.ElapsedMilliseconds + " ms: lines " + (Line.Count + Tail.Count)
                        + ", pour " + pourMs + " ms" + (drawMs >= 0 ? ", text " + (drawMs - pourMs) + " ms" : "")
                        + (fitMs >= 0 ? ", layout " + (fitMs - drawMs) + " ms" : ""));
            }
            catch (Exception e) { Plugin.Caught("[dock] feed rebuild: " + e.Message); }
        }

        private static void Pour(List<ChatResponseMessage> batch)
        {
            foreach (var message in batch)
            {
                if (message == null) continue;
                var kind = (EChatMessageType)message.Type;
                var had = Last(Talk);
                Talk.AddMessage(message);
                var line = Last(Talk);
                if (line != null && !ReferenceEquals(line, had))
                    Repaint(line, Tint(kind),
                            kind == EChatMessageType.MSG_PRIVATE || kind == EChatMessageType.MSG_OFFLINE,
                            Lost.Contains(message));
            }
        }

        private static void Carry(bool again = false)
        {
            var kept = new List<ChatResponseMessage>();
            int mark = again ? Mathf.Clamp(_carryMark, 0, Line.Count) : Line.Count;
            for (int i = 0; i < Line.Count; i++)
            {
                var message = Line[i];
                if (message != null && (i >= mark || Kept((EChatMessageType)message.Type))) kept.Add(message);
            }
            foreach (var message in Tail)
                if (message != null && (again || Kept((EChatMessageType)message.Type))) kept.Add(message);
            if (again) Plugin.Trace("[dock] same move, scene loaded: keeping " + (Line.Count - mark + Tail.Count) + " messages that came after the map change");
            Plugin.Trace("[dock] location change: lines were " + (Line.Count + Tail.Count) + ", keeping " + kept.Count
                + ", in fight " + Battle.Content.Count);
            Line.Clear();
            Tail.Clear();
            Line.AddRange(kept);
            _tailUntil = 0f;
            _carryMark = Line.Count;
            _snapDown = true;
            ChatStay.Settle();
        }

        private static bool Kept(EChatMessageType kind)
        {
            return Personal(kind) || kind == EChatMessageType.MSG_TEAM
                || kind == EChatMessageType.MSG_ADMIN || kind == EChatMessageType.MSG_GLOBAL
                || kind == EChatMessageType.MSG_INFO;
        }

        private static void Flush()
        {
            if (Tail.Count == 0) return;
            Line.AddRange(Tail);
            Tail.Clear();
        }

        private static void Trim()
        {
            while (Line.Count + Tail.Count > Keep)
            {
                if (Line.Count > 0) { Lost.Remove(Line[0]); Line.RemoveAt(0); }
                else { Lost.Remove(Tail[0]); Tail.RemoveAt(0); }
            }
        }

        private static void TabMark()
        {
            var label = SheetLabels[0];
            if (label == null) return;
            label.color = _tab == 0 ? WardrobeLook.OnAccent : _unread ? WardrobeLook.Accent : WardrobeLook.Label;
        }

        private static bool Loud(EChatMessageType kind)
        {
            return kind == EChatMessageType.MSG_TEAM || kind == EChatMessageType.MSG_PRIVATE
                || kind == EChatMessageType.MSG_OFFLINE;
        }

        private static bool Personal(EChatMessageType kind)
        {
            return kind == EChatMessageType.MSG_PRIVATE || kind == EChatMessageType.MSG_OFFLINE
                || kind == EChatMessageType.MSG_CLAN || kind == EChatMessageType.MSG_ALLIANCE
                || kind == EChatMessageType.MSG_TROOP;
        }

        private static string Tint(EChatMessageType kind) => ChatColors.Tint(kind);

        internal static void Recolor()
        {
            _redo = true;
            _flushAt = 0f;
        }

        internal static bool Roomy(ChatContentHolder holder)
        {
            return ReferenceEquals(holder, Talk) || ReferenceEquals(holder, Battle) || ReferenceEquals(holder, Found);
        }

        internal static IList<ITextScrollerContent> Shown(ChatContentHolder holder) => holder.Content;

        internal static ChatPanelContent View => _view;

        internal static string Lines(ChatPanelContent panel)
        {
            var holder = ChatStay.Holder(panel);
            if (holder == null || !Roomy(holder)) { ChatFeed.Release(panel); return null; }
            string text = ChatFeed.Text(panel, holder.Content);
            if (text != null) return text;
            ChatFeed.Release(panel);
            var all = holder.Content;
            int used = 0, start = all.Count;
            while (start > 0 && all.Count - start < Page)
            {
                var item = all[start - 1];
                int size = item != null ? (item.GetText() ?? "").Length : 0;
                if (used + size > Letters && start < all.Count) break;
                used += size;
                start--;
            }
            Pen.Length = 0;
            for (int i = start; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                Pen.Append(all[i].GetText());
                Pen.Append(Environment.NewLine);
            }
            return Pen.ToString();
        }

        internal static void Redraw()
        {
            if (_view == null) return;
            try { ChatStay.Redraw(() => AccessTools.Method(typeof(ChatPanelContent), "OnChatChanged")?.Invoke(_view, null)); }
            catch (Exception e) { Plugin.Caught("[dock] feed redraw: " + e.Message); }
        }

        private static void Quiet(ChatContentHolder holder, Action fill)
        {
            var hook = AccessTools.Field(typeof(ChatContentHolder), "MessageAddedEvent");
            object saved = hook?.GetValue(holder);
            if (hook != null) hook.SetValue(holder, null);
            try { fill(); }
            finally { if (hook != null) hook.SetValue(holder, saved); }
        }

        private static ITextScrollerContent Last(ChatContentHolder holder)
        {
            var lines = holder != null ? holder.Content : null;
            return lines != null && lines.Count > 0 ? lines[lines.Count - 1] : null;
        }

        private static System.Reflection.FieldInfo TextField(Type kind)
        {
            System.Reflection.FieldInfo got;
            if (TextFields.TryGetValue(kind, out got)) return got;
            got = AccessTools.Field(kind, "_text");
            TextFields[kind] = got;
            return got;
        }

        private static void Repaint(ITextScrollerContent item, string tint, bool secret, bool lost = false)
        {
            try
            {
                var field = TextField(item.GetType());
                if (field == null) return;
                string line = field.GetValue(item) as string;
                if (string.IsNullOrEmpty(line)) return;
                if (tint != null) line = Paints2.Replace(line, "");
                if (secret)
                    line = Names.Replace(line, m => ChatLinks.Has(m.Groups[1].Value) ? m.Value
                        : (m.Groups[2].Success ? Lang.T(" приватно ") : "")
                        + "<link=" + m.Groups[1].Value + ">[<u>" + m.Groups[3].Value + "</u>]</link>");
                if (lost) line = FirstName.Replace(line, "</u></link> -> [] ", 1);
                if (tint != null) line = "<color=" + tint + ">" + line + "</color>";
                field.SetValue(item, line);
            }
            catch (Exception e) { Plugin.Caught("[dock] line color: " + e.Message); }
        }

        private static void Bottom()
        {
            if (_view == null || Time.unscaledTime > _bottomAt) { _urgent = false; return; }
            if (ChatStay.Held || !ChatStay.Following) { _bottomAt = 0f; _urgent = false; return; }
            try
            {
                ChatStay.ToBottom(ChatStay.Of(_view));
                if (_urgent)
                {
                    _urgent = false;
                    ChatStay.Settle();
                    Plugin.Trace("[dock] private or team message - scrolled chat to it");
                }
            }
            catch (Exception e) { Plugin.Caught("[dock] scroll: " + e.Message); }
        }

        internal static void Wipe()
        {
            try
            {
                WipeTalk();
                WipeBoard();
                if (_view != null) _view.SetChatContent(_tab == 1 ? Board() : Talk);
            }
            catch (Exception e) { Plugin.Caught("[dock] clear: " + e.Message); }
        }
    }
}
