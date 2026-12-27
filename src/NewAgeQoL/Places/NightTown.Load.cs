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
        internal static void Prepare()
        {
            try
            {
                if (_prepping || _ready || _busy || Mod.Instance == null || AssetSync.Off("NightTown")) return;
                AssetSync.Settle("NightTown");
                if (!File.Exists(Path.Combine(Folder, "illenium_night"))) return;
                _prepping = true;
                Phase("bundle");
                Watch(true);
                Mod.Instance.StartCoroutine(Prep());
            }
            catch (Exception e) { _prepping = false; Journal.Caught("[night] prepare: " + e.Message); }
        }

        private static void Drop()
        {
            if (!_ready) return;
            _ready = false;
            var scene = SceneManager.GetSceneByName(SceneName);
            if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            Journal.Trace("[night] prepared town not needed here, unloaded");
        }

        private static IEnumerator Prep()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var priority = Application.backgroundLoadingPriority;
            bool done = false;
            try
            {
                Application.backgroundLoadingPriority = ThreadPriority.High;
                FastUpload(true);
                NightLoad.Night(0.02f);
                if (_bundle == null) yield return Fetch();
                _bundleMs = clock.ElapsedMilliseconds;
                NightLoad.Night(0.1f);
                Phase("fx");
                if (_fx == null && File.Exists(Path.Combine(Folder, "illenium_night_fx")))
                {
                    var req = AssetBundle.LoadFromFileAsync(Path.Combine(Folder, "illenium_night_fx"));
                    yield return req;
                    _fx = req.assetBundle;
                    if (_fx != null) { _bloom = _fx.LoadAllAssets<Material>().FirstOrDefault(m => m.name == "bloom" && m.shader != null && m.shader.name == "Hidden/CityBloom"); _font = _fx.LoadAllAssets<Font>().FirstOrDefault(); _labelMat = _fx.LoadAllAssets<Material>().FirstOrDefault(m => m.name == "label"); }
                }
                if (_bundle == null) { Journal.Warn("[night] town bundle failed to load"); yield break; }
                long fxMs = clock.ElapsedMilliseconds - _bundleMs;
                Phase("scene read");
                var op = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
                if (op == null) { Journal.Warn("[night] scene failed to load"); yield break; }
                var waited = System.Diagnostics.Stopwatch.StartNew();
                long readMs = -1;
                while (!op.isDone && waited.ElapsedMilliseconds < 20000)
                {
                    if (readMs < 0 && op.progress >= 0.9f) { readMs = waited.ElapsedMilliseconds; Phase("scene activate"); }
                    NightLoad.Night(0.1f + 0.85f * Mathf.Clamp01(op.progress / 0.9f));
                    yield return null;
                }
                if (!op.isDone) { Journal.Warn("[night] scene still loading after 20 s"); yield return op; }
                long loadMs = waited.ElapsedMilliseconds;
                var scene = SceneManager.GetSceneByName(SceneName);
                if (!scene.IsValid() || !scene.isLoaded) yield break;
                Phase("scene hide");
                var step = System.Diagnostics.Stopwatch.StartNew();
                Remember(scene);
                long rememberMs = step.ElapsedMilliseconds;
                int kept = Keep(scene);
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var cam in root.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
                    root.SetActive(false);
                }
                _sceneMs = clock.ElapsedMilliseconds - _bundleMs;
                Phase("prepared");
                Journal.Trace("[night] prepare steps: bundle " + _bundleMs + " ms, fx " + fxMs + " ms, scene read " + (readMs < 0 ? loadMs : readMs) + " ms, scene activate " + (readMs < 0 ? 0 : loadMs - readMs) + " ms, remember light " + rememberMs + " ms, kept in memory " + kept + " assets, hide " + (step.ElapsedMilliseconds - rememberMs) + " ms, " + Stats(scene));
                NightLoad.Night(0.95f);
                done = true;
            }
            finally
            {
                Application.backgroundLoadingPriority = priority;
                FastUpload(false);
                _prepping = false;
                _ready = done;
                if (!_busy) StopWatch(15f);
            }
        }

        private static int Keep(Scene scene)
        {
            Kept.Clear();
            if (!Roomy()) return 0;
            try
            {
                void Add(UnityEngine.Object o) { if (o != null) Kept.Add(o); }
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                        {
                            if (m == null) continue;
                            Add(m);
                            Add(m.shader);
                            foreach (int id in m.GetTexturePropertyNameIDs()) Add(m.GetTexture(id));
                        }
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) Add(mf.sharedMesh);
                    foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true)) Add(mc.sharedMesh);
                    foreach (var pr in root.GetComponentsInChildren<ParticleSystemRenderer>(true)) Add(pr.mesh);
                    foreach (var an in root.GetComponentsInChildren<Animation>(true))
                        foreach (AnimationState st in an) Add(st.clip);
                    foreach (var l in root.GetComponentsInChildren<Light>(true)) Add(l.cookie);
                }
                foreach (var d in _lit.Select(l => l.Map).Distinct())
                {
                    if (d == null) continue;
                    Add(d.lightmapColor);
                    Add(d.lightmapDir);
                    Add(d.shadowMask);
                }
            }
            catch (Exception e) { Journal.Caught("[night] keep assets: " + e.Message); }
            return Kept.Count;
        }

        private static void FastUpload(bool on)
        {
            try
            {
                if (on)
                {
                    if (_uploadSlice >= 0) return;
                    _uploadSlice = QualitySettings.asyncUploadTimeSlice;
                    _uploadBuffer = QualitySettings.asyncUploadBufferSize;
                    _uploadPersistent = QualitySettings.asyncUploadPersistentBuffer;
                    QualitySettings.asyncUploadTimeSlice = Math.Max(_uploadSlice, 8);
                    QualitySettings.asyncUploadBufferSize = Math.Max(_uploadBuffer, Roomy() ? 64 : 16);
                    QualitySettings.asyncUploadPersistentBuffer = true;
                }
                else
                {
                    if (_uploadSlice < 0) return;
                    QualitySettings.asyncUploadTimeSlice = _uploadSlice;
                    QualitySettings.asyncUploadBufferSize = _uploadBuffer;
                    QualitySettings.asyncUploadPersistentBuffer = _uploadPersistent;
                    _uploadSlice = -1;
                }
            }
            catch (Exception e) { Journal.Caught("[night] upload settings: " + e.Message); }
        }

        private static void Phase(string name) => _phase = name;

        private static void Watch(bool fresh = false)
        {
            _watchUntil = Time.realtimeSinceStartup + 60f;
            if (_watching) { if (fresh) _restart = true; return; }
            if (Mod.Instance == null) return;
            _watching = true;
            _restart = false;
            Mod.Instance.StartCoroutine(Frames());
        }

        private static void StopWatch(float after) =>
            _watchUntil = Mathf.Min(_watchUntil, Time.realtimeSinceStartup + after);

        private sealed class FrameLog
        {
            public readonly Dictionary<string, float> Total = new Dictionary<string, float>();
            public readonly Dictionary<string, int> Count = new Dictionary<string, int>();
            public readonly List<string> Order = new List<string>();
            public readonly System.Text.StringBuilder Slow = new System.Text.StringBuilder();
            public int Frames;
            public float Worst;
            public string WorstAt = "";

            public void Add(string at, float ms)
            {
                Frames++;
                if (!Total.ContainsKey(at)) { Total[at] = 0f; Count[at] = 0; Order.Add(at); }
                Total[at] += ms;
                Count[at]++;
                if (ms > Worst) { Worst = ms; WorstAt = at; }
                if (ms >= 50f && Slow.Length < 2000) Slow.Append(at).Append(' ').Append(ms.ToString("0")).Append(" ms; ");
            }

            public void Report()
            {
                if (Frames == 0) return;
                Journal.Trace("[night] frames: " + Frames + ", worst " + Worst.ToString("0") + " ms in '" + WorstAt + "'; by phase: "
                    + string.Join(", ", Order.Select(p => "'" + p + "' " + Count[p] + " fr " + Total[p].ToString("0") + " ms"))
                    + (Slow.Length > 0 ? "; slow frames: " + Slow : ""));
            }
        }

        private static IEnumerator Frames()
        {
            var log = new FrameLog();
            string was = _phase;
            float last = Time.realtimeSinceStartup;
            try
            {
                while (Time.realtimeSinceStartup < _watchUntil)
                {
                    yield return null;
                    float now = Time.realtimeSinceStartup;
                    float ms = (now - last) * 1000f;
                    last = now;
                    if (_restart)
                    {
                        _restart = false;
                        log.Report();
                        log = new FrameLog();
                        was = "bundle";
                    }
                    log.Add(was == _phase ? was : was + ">" + _phase, ms);
                    was = _phase;
                }
            }
            finally
            {
                _watching = false;
                log.Report();
            }
        }

        private static string Stats(Scene scene)
        {
            try
            {
                int renderers = 0, lights = 0, tris = 0, readable = 0;
                var meshes = new HashSet<Mesh>();
                var textures = new HashSet<Texture>();
                var heavy = new List<KeyValuePair<string, int>>();
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        renderers++;
                        foreach (var m in r.sharedMaterials)
                        {
                            if (m == null) continue;
                            foreach (int id in m.GetTexturePropertyNameIDs())
                            {
                                var t = m.GetTexture(id);
                                if (t != null) textures.Add(t);
                            }
                        }
                    }
                    lights += root.GetComponentsInChildren<Light>(true).Length;
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var mesh = mf.sharedMesh;
                        if (mesh == null || !meshes.Add(mesh)) continue;
                        if (mesh.isReadable) readable++;
                        int n = 0;
                        for (int i = 0; i < mesh.subMeshCount; i++) n += (int)(mesh.GetIndexCount(i) / 3);
                        tris += n;
                        heavy.Add(new KeyValuePair<string, int>(mesh.name + (mesh.isReadable ? " rw" : "") + " v" + mesh.vertexCount + " a" + mesh.vertexAttributeCount, n));
                    }
                }
                foreach (var d in LightmapSettings.lightmaps)
                {
                    if (d == null) continue;
                    if (d.lightmapColor != null) textures.Add(d.lightmapColor);
                    if (d.shadowMask != null) textures.Add(d.shadowMask);
                }
                var formats = textures.OfType<Texture2D>()
                    .GroupBy(t => t.format + " " + Math.Max(t.width, t.height))
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key + " x" + g.Count());
                return "renderers " + renderers + ", lights " + lights + ", meshes " + meshes.Count + " (" + tris + " tris, readable " + readable + "), textures " + textures.Count + ": " + string.Join(", ", formats)
                    + "; heaviest meshes: " + string.Join(", ", heavy.OrderByDescending(h => h.Value).Take(8).Select(h => h.Key + " " + h.Value + " tris"));
            }
            catch (Exception e) { return "stats failed: " + e.Message; }
        }

        private sealed class Lit
        {
            public Renderer Renderer;
            public LightmapData Map;
            public Vector4 Offset;
        }

        private static void Remember(Scene scene)
        {
            _lit.Clear();
            var all = LightmapSettings.lightmaps;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    int i = r.lightmapIndex;
                    if (i < 0 || i >= all.Length) continue;
                    _lit.Add(new Lit { Renderer = r, Map = all[i], Offset = r.lightmapScaleOffset });
                }
        }

        private static void Restore(Scene scene)
        {
            if (_lit.Count == 0) return;
            var ours = _lit.ToList();
            _lit.Clear();
            Relight(ours);
            Mod.Instance.StartCoroutine(Hold(scene, ours));
        }

        private static IEnumerator Hold(Scene scene, List<Lit> ours)
        {
            for (int i = 0; i < 5; i++)
            {
                yield return null;
                if (!scene.IsValid() || !scene.isLoaded) yield break;
                if (!Lost(ours)) continue;
                Journal.Trace("[night] the game put its own light over ours, frame " + (i + 1));
                Relight(ours);
                yield break;
            }
        }

        private static bool Lost(List<Lit> ours)
        {
            var maps = LightmapSettings.lightmaps;
            foreach (var key in ours.Where(l => l.Map != null).Select(l => l.Map.lightmapColor).Distinct())
                if (key != null && !maps.Any(d => d != null && d.lightmapColor == key)) return true;
            return false;
        }

        private static void Relight(List<Lit> ours)
        {
            var maps = LightmapSettings.lightmaps.ToList();
            var slots = new Dictionary<Texture2D, int>();
            int added = 0;
            foreach (var lit in ours)
            {
                if (lit.Renderer == null || lit.Map == null || lit.Map.lightmapColor == null) continue;
                var key = lit.Map.lightmapColor;
                if (!slots.TryGetValue(key, out int n))
                {
                    n = maps.FindIndex(d => d != null && d.lightmapColor == key);
                    if (n < 0) { maps.Add(lit.Map); n = maps.Count - 1; added++; }
                    slots[key] = n;
                }
                lit.Renderer.lightmapIndex = n;
                if (!lit.Renderer.isPartOfStaticBatch) lit.Renderer.lightmapScaleOffset = lit.Offset;
            }
            LightmapSettings.lightmaps = maps.ToArray();
            Journal.Trace("[night] baked light restored after the game's town: renderers " + ours.Count + ", lightmaps added " + added + ", total " + maps.Count);
        }

        internal static void Warm()
        {
            try
            {
                if (_warmed || _bundle != null || _pending != null || Mod.Instance == null || AssetSync.Off("NightTown") || AssetSync.Asking) return;
                if (!GameState.InWorld()) return;
                _warmed = true;
                if (!File.Exists(Path.Combine(Folder, "illenium_night"))) return;
                Mod.Instance.StartCoroutine(Fetch());
                Journal.Trace("[night] preloading town bundle in background");
            }
            catch (Exception e) { Journal.Caught("[night] preload: " + e.Message); }
        }

        private static IEnumerator Fetch()
        {
            if (_bundle != null) yield break;
            if (_pending == null) _pending = AssetBundle.LoadFromFileAsync(Path.Combine(Folder, "illenium_night"));
            var req = _pending;
            yield return req;
            if (_bundle == null) _bundle = req.assetBundle;
            _pending = null;
        }

        private static IEnumerator Run()
        {
            _busy = true;
            bool showing = false;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Watch();
            try
            {
                if (_prepping) Phase("wait prepare");
                while (_prepping && clock.ElapsedMilliseconds < 25000) yield return null;
                long waitMs = clock.ElapsedMilliseconds;
                if (!_ready) { Journal.Warn("[night] town not prepared, old town stays"); yield break; }
                _ready = false;
                var old = FindOld();
                var scene = SceneManager.GetSceneByName(SceneName);
                if (old == null || !scene.IsValid() || !scene.isLoaded) { Journal.Warn("[night] old town or night scene not found"); yield break; }
                Phase("show");
                showing = true;
                Hidden.Clear();
                _darkCam = null;
                var step = System.Diagnostics.Stopwatch.StartNew();
                Restore(scene);
                long relightMs = step.ElapsedMilliseconds;
                foreach (var root in scene.GetRootGameObjects()) root.SetActive(true);
                long activeMs = step.ElapsedMilliseconds;
                Apply(old, scene);
                long applyMs = step.ElapsedMilliseconds;
                GateBack(scene);
                long gateMs = step.ElapsedMilliseconds;
                Raise(scene);
                Judge(scene);
                long raiseMs = step.ElapsedMilliseconds;
                NightLoad.Release(true);
                Phase("shown");
                Journal.Trace("[night] timing: bundle " + _bundleMs + " ms, scene " + _sceneMs + " ms (alongside the game), waited after the game " + waitMs + " ms, apply " + (clock.ElapsedMilliseconds - waitMs) + " ms");
                Journal.Trace("[night] show steps: relight " + relightMs + " ms, activate " + (activeMs - relightMs) + " ms, apply " + (applyMs - activeMs) + " ms, gate " + (gateMs - applyMs) + " ms, click areas " + (raiseMs - gateMs) + " ms, release " + (step.ElapsedMilliseconds - raiseMs) + " ms");
            }
            finally
            {
                if (!showing) ShowOld();
                if (_labels != null) { _labels.enabled = true; _labels = null; }
                _busy = false;
                NightLoad.Release(false);
                StopWatch(3f);
            }
        }

        private static void Raise(Scene scene)
        {
            try
            {
                var data = ReadData();
                var renderers = new List<Renderer>();
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                        if (r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)) renderers.Add(r);
                int raised = 0;
                var said = new List<string>();
                var parts = new List<string>();
                foreach (var kv in data.Buildings)
                {
                    if (!Hits.TryGetValue(kv.Key, out var t) || t == null) continue;
                    var go = t.gameObject;
                    var box = kv.Value;
                    foreach (var r in renderers)
                    {
                        if (!r.name.StartsWith(kv.Key + "_") || r.name.EndsWith("_click")) continue;
                        var b = r.bounds;
                        var hit = new GameObject(r.name + "_hit");
                        hit.transform.SetParent(t, false);
                        hit.transform.position = b.center;
                        var bc = hit.AddComponent<BoxCollider>();
                        var sz = t.InverseTransformVector(b.size);
                        bc.size = new Vector3(Mathf.Max(0.05f, Mathf.Abs(sz.x)), Mathf.Max(0.05f, Mathf.Abs(sz.y)), Mathf.Max(0.05f, Mathf.Abs(sz.z)));
                        parts.Add(r.name);
                    }
                    if (t.GetComponentInChildren<MeshCollider>(false) != null) continue;
                    float hx = box.size.x * 0.5f, hz = box.size.z * 0.5f;
                    bool any = false;
                    float top = 0f;
                    foreach (var r in renderers)
                    {
                        var b = r.bounds;
                        if (b.size.x > box.size.x * 1.5f || b.size.z > box.size.z * 1.5f) continue;
                        if (Mathf.Abs(b.center.x - box.center.x) > hx || Mathf.Abs(b.center.z - box.center.z) > hz) continue;
                        top = any ? Mathf.Max(top, b.max.y) : b.max.y;
                        any = true;
                    }
                    if (!any) continue;
                    float have = 0f;
                    foreach (var c in t.GetComponentsInChildren<Collider>(false))
                        if (c.enabled) have = Mathf.Max(have, c.bounds.max.y);
                    if (top <= have + 0.15f) continue;
                    var add = go.AddComponent<BoxCollider>();
                    add.center = t.InverseTransformPoint(new Vector3(box.center.x, top * 0.5f, box.center.z));
                    var size = t.InverseTransformVector(new Vector3(box.size.x, top, box.size.z));
                    add.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
                    raised++;
                    said.Add(kv.Key + " " + have.ToString("0.00") + "->" + top.ToString("0.00"));
                }
                if (raised > 0) Journal.Trace("[night] click areas raised to the building tops: " + string.Join(", ", said));
                if (parts.Count > 0) Journal.Trace("[night] building parts made clickable: " + string.Join(", ", parts));
            }
            catch (Exception e) { Journal.Caught("[night] raise click areas: " + e.Message); }
        }
    }
}
