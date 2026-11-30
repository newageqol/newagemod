using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NewAgeQoL
{
    internal static partial class NightTown
    {
        private const int IlleniumLoc = 2;
        private const string SceneName = "Illenium_night";
        private static AssetBundle _bundle;
        private static AssetBundle _fx;
        private static Material _bloom;
        private static Material _labelMat;
        internal static readonly HashSet<string> Moved = new HashSet<string>();
        private static readonly Dictionary<string, Transform> Hits = new Dictionary<string, Transform>();
        private static Font _font;
        private static TMP_FontAsset _tmpFont;
        private static bool _busy;
        private static float _shadowDistance = -1;
        private static int _shadowCascades = -1;

        internal static string Folder => Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location) ?? "", "NightTown");

        internal static bool WillRun() =>
            Plugin.NewPlaces && !_busy && !_prepping && !_ready && File.Exists(Path.Combine(Folder, "illenium_night"));

        internal static bool SceneLoaded() => SceneManager.GetSceneByName(SceneName).isLoaded;

        internal static bool Held => _bundle != null || _ready || _prepping;

        internal static bool Busy() => SceneLoaded() || _busy || _prepping || _pending != null;

        internal static void Unload()
        {
            Kept.Clear();
            if (_bundle != null) { _bundle.Unload(true); _bundle = null; }
            if (_fx != null) { _fx.Unload(true); _fx = null; }
            _bloom = null;
            _labelMat = null;
            _font = null;
            _tmpFont = null;
        }

        private static bool Roomy() => SystemInfo.graphicsMemorySize >= 2000;

        internal static void Loaded()
        {
            try
            {
                var ud = Controllers.User;
                bool city = ud != null && ud.CurrentLocationId == IlleniumLoc;
                if (!city)
                {
                    Drop();
                    return;
                }
                if (_busy) return;
                if (AssetSync.Off("NightTown")) { Drop(); return; }
                if (!_prepping && !_ready)
                {
                    if (!File.Exists(Path.Combine(Folder, "illenium_night")))
                    {
                        Plugin.Trace("[night] town file missing: " + Folder);
                        return;
                    }
                    Prepare();
                    if (!_prepping && !_ready) return;
                }
                var old = FindOld();
                if (old != null) HideOld(old);
                Plugin.Instance.StartCoroutine(Run());
            }
            catch (Exception e) { Plugin.Fault("[night] start: " + e); }
            finally { NightLoad.GameDone(_busy); }
        }

        private static bool _prepping;
        private static bool _ready;
        private static long _bundleMs;
        private static long _sceneMs;

        private static readonly HashSet<UnityEngine.Object> Kept = new HashSet<UnityEngine.Object>();

        private static int _uploadSlice = -1;
        private static int _uploadBuffer = -1;
        private static bool _uploadPersistent;

        private static string _phase = "";
        private static bool _watching;
        private static float _watchUntil;

        private static bool _restart;

        private static readonly List<Lit> _lit = new List<Lit>();

        private static AssetBundleCreateRequest _pending;
        private static bool _warmed;

        private static Canvas _labels;

        private static bool _gateKnown;
        private static Vector3 _gatePos;
        private static Vector3 _gateSize;

        private static readonly List<GameObject> Hidden = new List<GameObject>();
        private static Camera _darkCam;
        private static CameraClearFlags _camFlags;
        private static Color _camColor;

        private static bool _light;
        private static bool _judged;
        private static bool _judging;
        private static bool _hdr;
        private static readonly HashSet<Light> _dimmed = new HashSet<Light>();
        private const float SlowFrameMs = 22f;
        private const float GainNeeded = 0.75f;
        private const float RetryAfter = 900f;
        private static float _retryAt;
    }

    [HarmonyPatch(typeof(StaticLocationLoadController), "AssetDataLoaded")]
    internal static class NightTownLoadPatch
    {
        private static void Postfix() => NightTown.Loaded();
    }

    [HarmonyPatch(typeof(ClearActionsOnLoadLevel), "OnLevelLoaded")]
    internal static class NightTownSceneGuard
    {
        private static bool Prefix(Scene scene, LoadSceneMode loadSceneMode) =>
            !(loadSceneMode == LoadSceneMode.Additive && scene.name == "Illenium_night");
    }

    [HarmonyPatch(typeof(ColliderNotifyObject), "OnPointerClick")]
    internal static class NightTownLeftOnly
    {
        private static bool Prefix(ColliderNotifyObject __instance, UnityEngine.EventSystems.PointerEventData eventData) =>
            eventData == null || eventData.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left || !NightTown.Moved.Contains(__instance.name);
    }

    [HarmonyPatch(typeof(StaticLocationLoadController), "OnDestroy")]
    internal static class NightTownLeavePatch
    {
        private static void Postfix() => NightTown.Left();
    }

    internal class NightClock : MonoBehaviour
    {
        private int _shown = -1;
        private float _next;

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            var now = Kyiv.Now;
            _next = Time.unscaledTime + (60 - now.Second);
            int stamp = now.Hour * 60 + now.Minute;
            if (stamp == _shown) return;
            _shown = stamp;
            Shader.SetGlobalFloat("_CityHour", now.Hour);
            Shader.SetGlobalFloat("_CityMin", now.Minute);
        }
    }

    internal class NightGlow : MonoBehaviour
    {
        public Material mat;
        public int iterations = 6;
        public float threshold = 1.0f;
        public float intensity = 0.6f;
        private readonly RenderTexture[] _chain = new RenderTexture[8];

        private void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            mat.SetFloat("_Threshold", threshold);
            mat.SetFloat("_Knee", threshold * 0.6f);
            mat.SetFloat("_Intensity", intensity);
            int w = src.width / 2, h = src.height / 2;
            var fmt = src.format;
            var cur = _chain[0] = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(src, cur, mat, 0);
            int n = 1;
            for (; n < iterations && n < _chain.Length; n++)
            {
                w /= 2; h /= 2;
                if (h < 2) break;
                _chain[n] = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(cur, _chain[n], mat, 1);
                cur = _chain[n];
            }
            for (int i = n - 2; i >= 0; i--)
            {
                Graphics.Blit(cur, _chain[i], mat, 2);
                RenderTexture.ReleaseTemporary(cur);
                cur = _chain[i];
            }
            mat.SetTexture("_BloomTex", cur);
            Graphics.Blit(src, dst, mat, 3);
            RenderTexture.ReleaseTemporary(cur);
        }

        private void Update()
        {
            if (!SceneManager.GetSceneByName("Illenium_night").isLoaded) Destroy(this);
        }
    }
}
