using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;

namespace NewAgeQoL
{
    [HarmonyPatch]
    internal static class BundleTwins
    {
        private static readonly List<FileAssetBundle> Leaving = new List<FileAssetBundle>();

        [HarmonyPrefix, HarmonyPatch(typeof(AssetLoader), nameof(AssetLoader.UnloadAssetBundle))]
        private static void Doom(IAssetBundle assetBundle)
        {
            if (!(assetBundle is FileAssetBundle file)) return;
            Leaving.RemoveAll(b => b == null || !Loaded(b));
            Leaving.Add(file);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(FileAssetBundle), nameof(FileAssetBundle.LoadAssetBundleAsync))]
        private static void BeforeAsync(FileAssetBundle __instance) => Free(__instance);

        [HarmonyPrefix, HarmonyPatch(typeof(FileAssetBundle), nameof(FileAssetBundle.LoadAssetBundle))]
        private static void BeforeSync(FileAssetBundle __instance) => Free(__instance);

        private static void Free(FileAssetBundle fresh)
        {
            try
            {
                string path = fresh.assetBundlePath;
                for (int i = Leaving.Count - 1; i >= 0; i--)
                {
                    var old = Leaving[i];
                    if (old == fresh || !string.Equals(old.assetBundlePath, path, StringComparison.OrdinalIgnoreCase)) continue;
                    Leaving.RemoveAt(i);
                    if (!Loaded(old)) continue;
                    old.Unload(false);
                    Journal.Log?.LogInfo("[loading] " + System.IO.Path.GetFileName(path) + " requested again before the previous copy was unloaded - unloaded it right away");
                }
            }
            catch (Exception e) { Journal.Warn("[loading] repeated model: " + e.Message); }
        }

        private static bool Loaded(FileAssetBundle b) => b.assetBundle != null;
    }

    [HarmonyPatch]
    internal static class LoaderGuard
    {

        [HarmonyPostfix, HarmonyPatch(typeof(AssetLoader), nameof(AssetLoader.LoadNext))]
        private static void Queue(AssetLoader __instance, ref IEnumerator __result) => __result = Run(__result, "queue", __instance);

        [HarmonyPostfix, HarmonyPatch(typeof(AssetLoader), nameof(AssetLoader.HandleAssetBundle))]
        private static void Handle(ref IEnumerator __result) => __result = Run(__result, "handle", null);

        [HarmonyPostfix, HarmonyPatch(typeof(AssetData), nameof(AssetData.LoadAssetBundleData), new Type[] { })]
        private static void Whole(ref IEnumerator __result) => __result = Run(__result, "model", null);

        [HarmonyPostfix, HarmonyPatch(typeof(AssetData), nameof(AssetData.LoadAssetBundleData), new[] { typeof(string) })]
        private static void Part(ref IEnumerator __result) => __result = Run(__result, "model part", null);

        private static IEnumerator Run(IEnumerator inner, string what, AssetLoader loader)
        {
            while (true)
            {
                object step = null;
                bool more = false, failed = false;
                try
                {
                    more = inner.MoveNext();
                    if (more) step = inner.Current;
                }
                catch (Exception e)
                {
                    failed = true;
                    Journal.Warn("[loading] " + what + " crashed, without the mod the game would hang on endless loading: " + e.GetType().Name + ": " + e.Message);
                }
                if (failed)
                {
                    if (loader != null) Revive(loader);
                    yield break;
                }
                if (!more) yield break;
                yield return step;
            }
        }

        private static void Revive(AssetLoader loader)
        {
            try
            {
                if (loader._current is AssetLoadResults stuck && stuck.keepWaiting)
                {
                    try { stuck.FireAssetsLoadedEvent(); }
                    catch (Exception e) { Journal.Warn("[loading] waiting models: " + e.Message); }
                }
                if (!loader.IsEmpty())
                    loader.StartCoroutine(loader.LoadNext());
                else loader._current = null;
            }
            catch (Exception e) { Journal.Warn("[loading] queue did not recover: " + e.Message); }
        }
    }
}
