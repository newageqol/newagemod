using System;
using HarmonyLib;

namespace NewAgeQoL
{
    [HarmonyPatch(typeof(SingleImageLoader), nameof(SingleImageLoader.LoadThingImage))]
    internal static class ThingIconDisk
    {

        private static bool Prefix(SingleImageLoader __instance, string spriteName, Action afterSuccessLoaded)
        {
            try
            {
                if (string.IsNullOrEmpty(spriteName)) return true;
                if (AtlasUtils.GetThingSprite(spriteName) != null) return true;
                var sprite = WardrobeIcons.Saved(spriteName);
                if (sprite == null) return true;
                __instance.SetImage(sprite, false, afterSuccessLoaded);
                __instance._loadCanceled = true;
                return false;
            }
            catch (Exception e)
            {
                Journal.Caught("[icons] thing picture from disk '" + spriteName + "': " + e.Message);
                return true;
            }
        }
    }
}
