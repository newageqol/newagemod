using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(Preloader), nameof(Preloader.InternalUpdateMainIndicator))]
    internal static class PreloaderSmoothPatch
    {

        private static bool Prefix(Preloader __instance, float progress)
        {
            try
            {
                var gems = __instance.Gems;
                if (gems == null) return true;
                var smooth = __instance.GetComponent<PreloaderSmooth>();
                if (smooth == null)
                {
                    smooth = __instance.gameObject.AddComponent<PreloaderSmooth>();
                    smooth.Gems = gems;
                }
                smooth.Aim(progress);
                return false;
            }
            catch (Exception e)
            {
                Journal.Caught("[loading] smooth ring: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(Preloader), nameof(Preloader.Show))]
    internal static class PreloaderPicturePatch
    {
        private static void Prefix(ref bool isNewScene) => isNewScene = true;
    }

    internal sealed class PreloaderSmooth : MonoBehaviour
    {
        internal Image Gems;

        private float _target;

        internal void Aim(float progress)
        {
            float next = Mathf.Clamp01(progress);
            if (Gems != null && (next < Gems.fillAmount || next >= 1f)) Gems.fillAmount = next;
            _target = next;
        }

        private void Update()
        {
            if (Gems == null) return;
            float now = Gems.fillAmount;
            if (now >= _target) return;
            float speed = Mathf.Max(0.6f, (_target - now) * 6f);
            Gems.fillAmount = Mathf.MoveTowards(now, _target, speed * Time.unscaledDeltaTime);
        }
    }
}
