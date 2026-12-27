using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(GlobalMapController), nameof(GlobalMapController.OnGlobalPositionResponse))]
    internal static class MapCenter
    {
        private static bool _fought;

        internal static void Tick()
        {
            if (GameState.InCombat()) _fought = true;
        }

        private static void Postfix(GlobalMapController __instance)
        {
            try
            {
                if (!_fought || __instance == null || Mod.Instance == null) return;
                _fought = false;
                Mod.Instance.StartCoroutine(Later(__instance));
            }
            catch (Exception e) { Journal.Caught("[map center] " + e.Message); }
        }

        private static IEnumerator Later(GlobalMapController map)
        {
            yield return null;
            yield return null;
            Center(map);
        }

        private static void Center(GlobalMapController map)
        {
            try
            {
                if (map == null) return;
                var cc = map._cameraControl;
                var cam = cc != null && cc.gridCamera != null ? cc.gridCamera : Camera.main;
                if (cc == null || cam == null) return;
                var spots = map.Vertices;
                int at = map._currentPosition;
                if (spots == null || at < 0 || at >= spots.Length || spots[at] == null || spots[at].VertexGameObject == null) return;
                var spot = spots[at].VertexGameObject.transform.position;

                var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                var ground = new Plane(Vector3.up, spot);
                float far;
                if (!ground.Raycast(ray, out far)) return;
                var seen = ray.GetPoint(far);
                var t = cam.transform;
                var want = t.position + new Vector3(spot.x - seen.x, 0f, spot.z - seen.z);
                cc.SetCameraPosition(want);
                map.OnCameraPositionChanged();
                Journal.Trace("[map center] camera centered on point " + at + " after the fight: " + t.position);
            }
            catch (Exception e) { Journal.Caught("[map center] " + e.Message); }
        }
    }
}
