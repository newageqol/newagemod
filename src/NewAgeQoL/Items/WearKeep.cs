using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Transport.Messages.Responses.User.Inventory;
using UnityEngine;

namespace NewAgeQoL
{
    internal static class WearKeep
    {
        private const string Bones = "assets/bonenames.asset";
        private const string Shape = "assets/rendererobject.prefab";
        private const string Weapons = "things/weapons/";
        private const int Underground = 1007;
        private const float Patience = 1.5f;

        private static Dictionary<string, AssetData> _kept = new Dictionary<string, AssetData>();
        private static GlobalMapController _map;
        private static GlobalMapController _held;
        private static bool _dressed;
        private static bool _opening;

        private static Dictionary<string, AssetData> Parts(CharacterWearEngine engine) =>
            engine != null ? engine._characterAssets : null;

        private static bool Here(GlobalMapController map) =>
            map != null && ReferenceEquals(map, _map) && map._characterContainer is GameObject box && box != null;

        private static int Me()
        {
            var info = Controllers.User?.UserInfo;
            return info != null ? info.UserId : 0;
        }

        private static bool Whole(string name, AssetData part)
        {
            if (part == null) return false;
            if (name.StartsWith(Weapons, StringComparison.Ordinal)) return !part.IsEmptyMainAsset && part.GetMainAsset<GameObject>() != null;
            return part.LoadAsset<GameObject>(Shape) != null && part.LoadAsset<StringHolder>(Bones) != null;
        }

        internal static void Enter(GlobalMapController map)
        {
            _map = map;
            _held = null;
            _dressed = false;
            _opening = true;
            if (_kept.Count == 0) return;
            var parts = Parts(map.Engine);
            if (parts == null) return;
            int given = 0;
            foreach (var pair in _kept)
            {
                if (parts.ContainsKey(pair.Key) || !Whole(pair.Key, pair.Value)) continue;
                parts[pair.Key] = pair.Value;
                given++;
            }
            Journal.Seldom("[wear keep] own character parts taken from memory: " + given);
        }

        internal static void Opened() => _opening = false;

        internal static bool Ready(CharacterWearEngine engine, PlayerCharacter who)
        {
            if (_kept.Count == 0 || who == null || !Here(_map)) return false;
            if (who.UserId != Me() || !ReferenceEquals(_map._character, who)) return false;
            var parts = Parts(engine);
            if (parts == null) return false;
            foreach (var slot in ESlots.GetVisualSlots())
            {
                string name = who.GetBodyPart(slot);
                if (name == null) continue;
                if (!parts.TryGetValue(name, out var part) || !Whole(name, part)) return false;
            }
            if (!_opening) engine.InternalAddCharacter(who);
            else if (Mod.Instance != null) Mod.Instance.StartCoroutine(Later(engine, _map, who));
            else return false;
            return true;
        }

        private static IEnumerator Later(CharacterWearEngine engine, GlobalMapController map, PlayerCharacter who)
        {
            yield return null;
            if (!Here(map) || who.IsDisabled) yield break;
            try { engine.InternalAddCharacter(who); }
            catch (Exception e)
            {
                Journal.Warn("[wear keep] late body from memory failed, loading from disk: " + (e.InnerException ?? e));
                Forget(engine, who);
                engine.AddCharacter(who, EPriority.HIGH);
            }
        }

        internal static void Forget(CharacterWearEngine engine, PlayerCharacter who)
        {
            var parts = Parts(engine);
            if (parts != null)
                foreach (var name in _kept.Keys) parts.Remove(name);
            _kept = new Dictionary<string, AssetData>();
            if (who == null || engine == null) return;
            engine.RemoveCharacter(who);
            who.IsDisabled = false;
        }

        internal static void Learn(CharacterWearEngine engine, int userId)
        {
            if (!Here(_map) || userId != Me()) return;
            if (!(_map._character is PlayerCharacter who) || who.UserId != userId) return;
            var parts = Parts(engine);
            if (parts == null) return;
            var fresh = new Dictionary<string, AssetData>();
            foreach (var slot in ESlots.GetVisualSlots())
            {
                Take(parts, fresh, who.GetBodyPart(slot));
                Take(parts, fresh, PlayerCharacter.GetDefaultBodyPart((ERaces)who.Race, who.Gender, slot));
            }
            if (fresh.Count > 0) _kept = fresh;
        }

        private static void Take(Dictionary<string, AssetData> from, Dictionary<string, AssetData> into, string name)
        {
            if (name == null || into.ContainsKey(name)) return;
            if (from.TryGetValue(name, out var part) && Whole(name, part)) into[name] = part;
        }

        internal static bool Hold(GlobalMapController map, bool begun)
        {
            if (begun || _dressed || !Here(map) || Mod.Instance == null) return false;
            if (map.UserData == null || map.UserData.MapId == Underground) return false;
            if (ReferenceEquals(_held, map)) return true;
            _held = map;
            Mod.Instance.StartCoroutine(Wait(map));
            return true;
        }

        private static IEnumerator Wait(GlobalMapController map)
        {
            float until = Time.unscaledTime + Patience;
            while (ReferenceEquals(_held, map) && Time.unscaledTime < until) yield return null;
            if (!ReferenceEquals(_held, map)) yield break;
            Journal.Warn("[wear keep] no answer about worn things in " + Patience + " s, showing the map without it");
            Release(map);
        }

        internal static void Worn(GlobalMapController map, object msg)
        {
            if (!ReferenceEquals(map, _map)) return;
            if (msg is InventoryWearResponseMessage wear && wear.UserId > 0 && wear.UserId != Me()) return;
            _dressed = true;
            if (ReferenceEquals(_held, map)) Release(map);
        }

        private static void Release(GlobalMapController map)
        {
            _held = null;
            _dressed = true;
            if (!Here(map)) return;
            try { map.OnCharacterGameObjectChanged(); }
            catch (Exception e)
            {
                Journal.Warn("[wear keep] map start: " + (e.InnerException ?? e));
                Preloader.Close();
            }
        }
    }

    [HarmonyPatch(typeof(GlobalMapController), nameof(GlobalMapController.Init))]
    internal static class WearKeepMapPatch
    {
        private static void Prefix(GlobalMapController __instance)
        {
            try { WearKeep.Enter(__instance); }
            catch (Exception e) { Journal.Caught("[wear keep] map: " + e.Message); }
        }

        private static void Finalizer() => WearKeep.Opened();
    }

    [HarmonyPatch(typeof(CharacterWearEngine), nameof(CharacterWearEngine.LoadDefaultCharacterParts))]
    internal static class WearKeepBodyPatch
    {
        private static bool Prefix(CharacterWearEngine __instance, PlayerCharacter character)
        {
            try { return !WearKeep.Ready(__instance, character); }
            catch (Exception e)
            {
                Journal.Warn("[wear keep] body from memory failed, loading from disk: " + (e.InnerException ?? e));
                WearKeep.Forget(__instance, character);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(CharacterWearEngine), nameof(CharacterWearEngine.RecreateCharacterGameObject))]
    internal static class WearKeepLearnPatch
    {
        private static void Postfix(CharacterWearEngine __instance, int userId)
        {
            try { WearKeep.Learn(__instance, userId); }
            catch (Exception e) { Journal.Caught("[wear keep] learn: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(GlobalMapController), nameof(GlobalMapController.OnCharacterGameObjectChanged))]
    internal static class WearKeepHoldPatch
    {
        private static bool Prefix(GlobalMapController __instance, bool ____gameObjectInitialized)
        {
            try { return !WearKeep.Hold(__instance, ____gameObjectInitialized); }
            catch (Exception e)
            {
                Journal.Caught("[wear keep] hold: " + e.Message);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(GlobalMapController), nameof(GlobalMapController.OnInventoryWear))]
    internal static class WearKeepWornPatch
    {
        private static void Postfix(GlobalMapController __instance, object msg)
        {
            try { WearKeep.Worn(__instance, msg); }
            catch (Exception e) { Journal.Caught("[wear keep] worn: " + e.Message); }
        }
    }
}
