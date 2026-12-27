using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(StaticLocationLoadController), nameof(StaticLocationLoadController.AssetDataLoaded))]
    internal static class TownZoom
    {
        private static void Postfix(StaticLocationLoadController __instance)
        {
            try
            {
                var infos = __instance._sceneObjectInfos;
                if (infos == null) return;
                bool town = false;
                foreach (var i in infos)
                    if (i != null && i.ObjectType == EObjectType.LeaveTown) { town = true; break; }
                if (town && Mod.Instance != null) Mod.Instance.StartCoroutine(Later());
            }
            catch (Exception e) { Journal.Caught("[zoom] " + e.Message); }
        }

        private static IEnumerator Later()
        {
            yield return null;
            yield return null;
            Out(UnityEngine.Object.FindObjectOfType<CameraControl>());
        }

        internal static void Out(CameraControl cc)
        {
            try
            {
                if (cc == null) return;
                var t = cc.gridCamera != null ? cc.gridCamera.transform : Camera.main != null ? Camera.main.transform : null;
                if (t == null || cc.constraint is null) return;
                var start = t.position;
                var rot = t.rotation;
                for (int k = 0; k < 80; k++)
                {
                    if (!cc.checkConstraints(out var next, t.position - t.forward * 0.25f, true)) break;
                    if (float.IsNaN(next.x) || (next - t.position).sqrMagnitude < 1e-6f) break;
                    t.position = next;
                }
                t.rotation = rot;
                if (!Physics.Raycast(t.position, t.forward, 300f))
                {
                    t.position = start;
                    Journal.Trace("[zoom] camera lost the ground after zooming out, restored");
                    return;
                }
                Journal.Trace("[zoom] town camera zoomed out: " + t.position);
            }
            catch (Exception e) { Journal.Caught("[zoom] out: " + e.Message); }
        }
    }
}
