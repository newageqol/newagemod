using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using HarmonyLib;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed class WardrobeTicker : MonoBehaviour
    {
        private void Update()
        {
            try { Wardrobe.Tick(); }
            catch (Exception e) { Plugin.Warn("[wardrobe] tick: " + e.Message); }
        }
    }

    internal static class WardrobeIcons
    {
        private static readonly Dictionary<string, Sprite> Sharp = new Dictionary<string, Sprite>();
        private static readonly HashSet<string> Loading = new HashSet<string>();

        internal static Sprite Get(string image)
        {
            if (string.IsNullOrEmpty(image)) return null;
            Sprite sprite;
            if (Sharp.TryGetValue(image, out sprite))
            {
                if (sprite != null) return sprite;
                Sharp.Remove(image);
                Loading.Remove(image);
            }
            try
            {
                sprite = AtlasUtils.GetThingSprite(image);
                if (sprite != null) return sprite;
            }
            catch (System.Exception slip) { Plugin.Slip("[Wardrobe.Icons]", slip); }
            return Saved(image);
        }

        internal static Sprite Saved(string image)
        {
            if (string.IsNullOrEmpty(image)) return null;
            Sprite sprite;
            if (Sharp.TryGetValue(image, out sprite))
            {
                if (sprite != null) return sprite;
                Sharp.Remove(image);
                Loading.Remove(image);
            }
            Load(image);
            return Sharp.TryGetValue(image, out sprite) && sprite != null ? sprite : null;
        }

        private static string Folder => System.IO.Path.Combine(System.IO.Path.Combine(BepInEx.Paths.CachePath, "NewAgeQoL"), "things");

        private static void Load(string image)
        {
            if (!Loading.Add(image)) return;
            string file = null;
            try
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(image, "^[A-Za-z0-9_\\-]+$"))
                {
                    file = System.IO.Path.Combine(Folder, image + ".png");
                    if (System.IO.File.Exists(file) && Make(image, System.IO.File.ReadAllBytes(file))) return;
                }
            }
            catch (Exception e) { Plugin.Caught("[wardrobe] picture '" + image + "' from cache: " + e.Message); }
            if (Plugin.Instance == null) return;
            Plugin.Instance.StartCoroutine(Fetch(image, file));
        }

        private static System.Collections.IEnumerator Fetch(string image, string file)
        {
            var req = UnityEngine.Networking.UnityWebRequest.Get("https://files.nura.biz/site/images/things100x100/" + StringUtils.NormalizeExtension(image, ".png"));
            req.timeout = 30;
            yield return req.SendWebRequest();
            byte[] data = req.responseCode == 200 && string.IsNullOrEmpty(req.error) && req.downloadHandler != null ? req.downloadHandler.data : null;
            string error = req.error;
            req.Dispose();
            if (data == null || !Make(image, data))
            {
                Plugin.Trace("[wardrobe] picture '" + image + "' did not load: " + error);
                yield break;
            }
            if (file == null) yield break;
            try
            {
                System.IO.Directory.CreateDirectory(Folder);
                System.IO.File.WriteAllBytes(file, data);
            }
            catch (Exception e) { Plugin.Caught("[wardrobe] picture '" + image + "' was not saved: " + e.Message); }
        }

        private static bool Make(string image, byte[] data)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, data))
            {
                UnityEngine.Object.Destroy(texture);
                return false;
            }
            texture.name = "qol_thing_" + image;
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sharp[image] = sprite;
            return true;
        }
    }

    [HarmonyPatch(typeof(SetupDialog), "Start")]
    public static class WardrobeButtonPatch
    {
        [HarmonyPriority(Priority.Low)]
        private static void Postfix(SetupDialog __instance)
        {
            try
            {
                if (!SideButtons.InWorld()) return;
                var reset = AccessTools.Field(typeof(SetupDialog), "ResetChatButton")?.GetValue(__instance) as Button;
                if (reset == null) return;
                var src = (RectTransform)reset.transform;
                if (src.parent != null && src.parent.Find("QoLWardrobeButton") != null) return;
                Clone(reset, "QoLWardrobeButton", 1, Lang.T("Переодевалка"), Wardrobe.Open);
                Clone(reset, "QoLKuButton", 2, Lang.T("Калькулятор КУ"), KuCalc.Open);
                var last = Clone(reset, "QoLCraftButton", 3, Lang.T("Калькулятор крафта"), CraftCalc.Show);
                __instance.StartCoroutine(Fit(__instance, last, 3));
            }
            catch (Exception e) { Plugin.Fault("[wardrobe] settings button: " + e.Message); }
        }

        private static RectTransform Clone(Button reset, string name, int step, string text, Action open)
        {
            var src = (RectTransform)reset.transform;
            var go = UnityEngine.Object.Instantiate(reset.gameObject, src.parent);
            Clones.StripHotkeys(go, reset.gameObject);
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = src.anchorMin; rt.anchorMax = src.anchorMax; rt.pivot = src.pivot;
            rt.sizeDelta = src.sizeDelta;
            rt.localScale = src.localScale;
            rt.anchoredPosition = src.anchoredPosition - new Vector2(0f, step * (src.rect.height + 10f));
            foreach (var t in go.GetComponentsInChildren<Text>(true)) t.text = text;
            var btn = go.GetComponent<Button>();
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                try { UnityEngine.Object.FindObjectOfType<SetupDialog>()?.Close(); }
                catch (System.Exception slip) { Plugin.Slip("[Wardrobe.Icons]", slip); }
                open();
            });
            return rt;
        }

        private static IEnumerator Fit(SetupDialog dialog, RectTransform button, int steps)
        {
            float grown = 0f;
            for (int step = 0; step < 12; step++)
            {
                yield return null;
                if (dialog == null || button == null) yield break;
                var column = button.parent as RectTransform;
                var root = dialog.transform as RectTransform;
                if (column == null || root == null) yield break;
                var home = root.parent as RectTransform;
                if (home != null && home.GetComponent<LayoutGroup>() != null) yield break;
                float h = button.rect.height;
                if (h < 5f || column.rect.height < 5f) continue;
                var mine = new Vector3[4];
                var box = new Vector3[4];
                button.GetWorldCorners(mine);
                column.GetWorldCorners(box);
                float scale = root.lossyScale.y > 0f ? root.lossyScale.y : 1f;
                float over = (box[0].y - mine[0].y) / scale + 12f;
                if (step == 0)
                    Plugin.Trace("[wardrobe] settings button: column " + column.name + " height " + column.rect.height.ToString("0")
                                 + ", button anchors " + button.anchorMin + "-" + button.anchorMax + ", overflows by " + over.ToString("0"));
                if (over <= 1f) yield break;
                if (grown >= steps * (h + 10f)) yield break;
                float by = Mathf.Min(over, steps * (h + 10f) - grown);
                root.sizeDelta = new Vector2(root.sizeDelta.x, root.sizeDelta.y + by);
                grown += by;
                Plugin.Trace("[wardrobe] settings window grew by " + by.ToString("0") + ", total " + grown.ToString("0"));
            }
        }
    }
}
