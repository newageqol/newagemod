using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NewAgeQoL
{
    internal static class GameState
    {
        private static string _scene;
        private static bool _sceneHooked;
        private static float _sceneAt;
        private static readonly Dictionary<int, string> SceneNames = new Dictionary<int, string>();

        internal static bool InCombat()
        {
            try { return IsScene(EUnityScene.CombatLocation); }
            catch { return false; }
        }

        internal static bool InWorld()
        {
            try
            {
                var ud = Controllers.User;
                if (ud == null || !ud.LoggedIn) return false;
                return !IsScene(EUnityScene.Launch) && !IsScene(EUnityScene.CreateCharacter);
            }
            catch { return false; }
        }

        internal static bool LoggedIn()
        {
            try
            {
                var ud = Controllers.User;
                return ud != null && ud.LoggedIn;
            }
            catch { return false; }
        }

        internal static string Scene()
        {
            if (!_sceneHooked)
            {
                _sceneHooked = true;
                SceneManager.activeSceneChanged += (from, to) => { _scene = null; _sceneAt = Time.unscaledTime; };
                SceneManager.sceneLoaded += (loaded, mode) => { _scene = null; _sceneAt = Time.unscaledTime; };
                SceneManager.sceneUnloaded += unloaded => _scene = null;
            }
            if (_scene != null) return _scene;
            try { _scene = SceneManager.GetActiveScene().name ?? ""; }
            catch { return ""; }
            return _scene;
        }

        internal static bool IsScene(EUnityScene scene)
        {
            int id = (int)scene;
            if (!SceneNames.TryGetValue(id, out var name))
            {
                try { name = SceneWorkFlow.GetSceneName(scene); }
                catch { name = null; }
                SceneNames[id] = name;
            }
            return name != null ? Scene() == name : SceneWorkFlow.IsCurrentScene(scene);
        }

        internal static bool SceneFresh
        {
            get
            {
                Scene();
                return Time.unscaledTime - _sceneAt < 3f;
            }
        }

        internal static ICombatData Combat()
        {
            try { return Controllers.User?.CombatData; }
            catch { return null; }
        }

        internal static PlayerCharacter Body(ICombatData cd)
        {
            var me = cd != null ? cd.MyCharacter : null;
            if (me == null || cd.Characters == null) return null;
            return cd.Characters.TryGetValue(me.UserId, out var mine) && ReferenceEquals(mine, me) ? me : null;
        }

        internal static int MyId()
        {
            try
            {
                var info = Controllers.User?.UserInfo;
                return info != null ? info.UserId : 0;
            }
            catch { return 0; }
        }

        internal static string MyLogin()
        {
            try { return Controllers.User?.UserInfo?.Login ?? ""; }
            catch { return ""; }
        }

        internal static int Location()
        {
            try
            {
                var ud = Controllers.User;
                return ud != null ? ud.CurrentLocationId : -1;
            }
            catch { return -1; }
        }
    }
}
