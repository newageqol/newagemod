using System;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static partial class Changelog
    {
        private const float PanelW = 640f;
        private const float PanelH = 560f;

        private static GameObject _canvasGo;
        private static GameObject _panelGo;
        private static Text _state;
        private static Button _action;
        private static Text _actionText;
        private static Updater.Stage _shownStage;
        private static string _shownMessage;
        private static bool _shownAny;

        private sealed class Entry
        {
            internal string Version;
            internal string Head;
            internal string[] Lines;
        }

        private static readonly Entry[] Entries = Join(Recent(), Older());

        private static Entry[] Join(Entry[] recent, Entry[] older)
        {
            var all = new Entry[recent.Length + older.Length];
            recent.CopyTo(all, 0);
            older.CopyTo(all, recent.Length);
            return all;
        }

        private static bool _greeted;
    }
}
