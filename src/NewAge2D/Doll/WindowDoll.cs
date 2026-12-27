using HarmonyLib;
using Transport.Messages.Common.User.Wear;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;

namespace NewAge2D;

[HarmonyPatch]
internal static class WindowDoll
{
    private const string DollName = "NewAge2D.Doll";
    private const float Room = 0.1f;
    internal const float PixelsPerUnit = 100f;

    private static readonly Dictionary<int, string> ImageByThing = new();
    private static readonly Dictionary<int, string> ImageBySlot = new();

    private static readonly HashSet<Renderer> Hidden = new();

    private static string _signature;
    private static int _job;
    private static float _worldLow;
    private static float _worldHigh;

    [HarmonyPrefix, HarmonyPatch(typeof(UserMenuCharacterSlotsPanelContent), nameof(UserMenuCharacterSlotsPanelContent.UpdateView))]
    private static void RememberImages(UserMenuCharacterSlotsPanelContent __instance, IDictionary<ESlots.SlotType, InventoryWearResponseMessageItem> wearedSlots)
    {
        var view = __instance._3DCharacter;
        if (view != null && !view.TryGetComponent<DollStage>(out _)) view.gameObject.AddComponent<DollStage>().Slots = __instance;
        if (wearedSlots == null) return;
        ImageBySlot.Clear();
        foreach (var pair in wearedSlots)
        {
            var item = pair.Value;
            if (item == null || string.IsNullOrEmpty(item.Image)) continue;
            ImageByThing[item.ThingId] = item.Image;
            ImageBySlot[(int)pair.Key] = item.Image;
            ThingImages.Learn(item.ThingId, item.Image);
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(UserMenuSlotsPanel3DCharacter), nameof(UserMenuSlotsPanel3DCharacter.SetCharacterCameraLayer))]
    private static void AfterLayer(UserMenuSlotsPanel3DCharacter __instance)
    {
        try { Refresh(__instance); }
        catch (Exception ex) { Plugin.Log.LogError("[doll] " + ex); }
    }

    private static void Refresh(UserMenuSlotsPanel3DCharacter panel)
    {
        if (!Plugin.FlashLook) return;
        var character = panel._character;
        if (character == null || !character.Initialized) return;
        var container = character._containerGameObject;
        if (container == null) return;

        bool any = false;
        var bounds = new Bounds();
        var weapons = new HashSet<Transform>();
        AddWeapons(weapons, character.LeftHandWeapon);
        AddWeapons(weapons, character.RightHandWeapon);
        Hidden.RemoveWhere(r => r == null);
        foreach (var renderer in container.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.gameObject.name == DollName) continue;
            if (renderer.enabled)
            {
                if (!InWeapon(renderer.transform, weapons))
                {
                    if (!any) { bounds = renderer.bounds; any = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
                Hidden.Add(renderer);
            }
            renderer.enabled = false;
        }
        if (any)
        {
            var root = container.transform;
            var center = bounds.center;
            float low = root.InverseTransformPoint(new Vector3(center.x, bounds.min.y, center.z)).y;
            float high = root.InverseTransformPoint(new Vector3(center.x, bounds.max.y, center.z)).y;
            if (high - low > 0.05f)
            {
                _worldLow = low;
                _worldHigh = high;
            }
        }
        if (_worldHigh - _worldLow <= 0.05f)
        {
            _worldLow = 0f;
            _worldHigh = 1.8f;
        }

        var request = new DollRequest
        {
            Race = character.Race,
            Gender = (int)character.Gender,
            Scale = Mathf.Clamp(Plugin.CfgScale.Value, 0.5f, 8f),
            Dense = true,
        };
        var missing = new List<string>();
        if (panel._slots is IList<InventorySlotMessage> slots)
        {
            foreach (var slot in slots)
            {
                if (slot == null || !Doll.IsVisualSlot(slot.SlotId)) continue;
                string image = null;
                if (slot.ThingId > 0) ImageByThing.TryGetValue(slot.ThingId, out image);
                if (image == null) ImageBySlot.TryGetValue(slot.SlotId, out image);
                if (image == null)
                {
                    missing.Add($"{slot.SlotId}:{slot.ThingId}");
                    continue;
                }
                request.Wear.Add(new DollWear { Slot = slot.SlotId, ThingId = slot.ThingId, Image = image });
            }
        }

        string signature = request.Signature;
        var doll = Find(container);
        if (signature == _signature && doll != null)
        {
            Place(doll, container, panel);
            return;
        }

        _signature = signature;
        int job = ++_job;
        float worldLow = _worldLow;
        float worldHigh = _worldHigh;
        float worldHeight = worldHigh - worldLow;
        if (Plugin.CfgVerbose.Value)
            Plugin.Say($"[doll] race {request.Race}, gender {request.Gender}, items {request.Wear.Count}"
                               + (missing.Count > 0 ? ", no image: " + string.Join(",", missing) : "")
                               + $", 3D height {worldHeight:0.00}");

        DollWorker.Enqueue(request, picture => MainThread.Post(() =>
        {
            if (job != _job) return;
            if (!Show(panel, container, request, picture, worldLow, worldHigh)) Restore();
        }));
    }

    private static void Restore()
    {
        foreach (var renderer in Hidden)
            if (renderer != null) renderer.enabled = true;
        Hidden.Clear();
        _signature = null;
    }

    private static void AddWeapons(HashSet<Transform> weapons, Weapon weapon)
    {
        var parts = weapon?.WeaponGameObjects;
        if (parts == null) return;
        foreach (var part in parts)
            if (part != null) weapons.Add(part.transform);
    }

    private static bool InWeapon(Transform item, HashSet<Transform> weapons)
    {
        if (weapons.Count == 0) return false;
        for (var t = item; t != null; t = t.parent)
            if (weapons.Contains(t)) return true;
        return false;
    }

    private static bool Show(UserMenuSlotsPanel3DCharacter panel, GameObject container, DollRequest request, DollPicture picture, float worldLow, float worldHigh)
    {
        if (panel == null || container == null) return true;
        if (picture.Error != null)
        {
            Plugin.Log.LogWarning("[doll] " + picture.Error + " - showing 3D model");
            return false;
        }
        if (Plugin.CfgVerbose.Value)
            foreach (string note in picture.Notes) Plugin.Say("[doll] " + note);

        var texture = new Texture2D(picture.Width, picture.Height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        texture.LoadRawTextureData(picture.Rgba);
        texture.Apply(false, true);

        var span = picture.Span;
        float worldHeight = worldHigh - worldLow;
        float pixelsPerUnit = (picture.BodyHeight > 1f ? picture.BodyHeight : picture.Height) / worldHeight;
        float spriteLow = span.Low / pixelsPerUnit;
        float spriteHigh = span.High / pixelsPerUnit;
        float boxLow = worldLow - worldHeight * Room;
        float boxHigh = worldHigh + worldHeight * Room;
        float fit = 1f;
        if (spriteHigh - spriteLow > boxHigh - boxLow)
        {
            fit = (boxHigh - boxLow) / (spriteHigh - spriteLow);
            pixelsPerUnit /= fit;
        }
        var sprite = Sprite.Create(texture, new Rect(0, 0, picture.Width, picture.Height),
            new Vector2(picture.PivotX, picture.PivotY), PixelsPerUnit, 0, SpriteMeshType.FullRect);

        var doll = Find(container) ?? Make(container);
        doll.GetComponent<DollBillboard>().Dress(sprite, request, span, PixelsPerUnit / pixelsPerUnit);
        Place(doll, container, panel);
        Plugin.Say($"[doll] shown {picture.Width}x{picture.Height}, body {picture.BodyHeight:0} px, {pixelsPerUnit:0} px per unit, fit {fit:0.00}, span {span.Left:0}..{span.Right:0}, body middle {span.Middle:0}");
        return true;
    }

    private static GameObject Find(GameObject container)
    {
        var child = container.transform.Find(DollName);
        return child != null ? child.gameObject : null;
    }

    private static GameObject Make(GameObject container)
    {
        var doll = new GameObject(DollName);
        doll.transform.SetParent(container.transform, false);
        var view = doll.AddComponent<SpriteRenderer>();
        var billboard = doll.AddComponent<DollBillboard>();
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
        if (shader != null)
        {
            billboard.Skin = new Material(shader);
            view.sharedMaterial = billboard.Skin;
        }
        else Plugin.Log.LogWarning("[doll] sprite shader not found, default material stays");
        return doll;
    }

    private static void Place(GameObject doll, GameObject container, UserMenuSlotsPanel3DCharacter panel)
    {
        int layer = LayerMask.NameToLayer("WindowGameObjectsLayer");
        doll.layer = layer >= 0 ? layer : container.layer;
        var billboard = doll.GetComponent<DollBillboard>();
        billboard.Eye = panel.GetComponentInChildren<Camera>(true);
        billboard.Body = container.transform;
        billboard.Stage = panel.GetComponent<DollStage>();
        doll.SetActive(true);
    }
}
