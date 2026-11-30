using System.Reflection;
using HarmonyLib;
using Model.Combat.Animation;
using UnityEngine;

namespace NewAge2D;

[HarmonyPatch]
internal static class Fighters
{
    internal const string DollName = "NewAge2D.Fighter";
    internal const string Living = "~";
    internal const float Caption = 30f;
    internal const float CaptionRaise = 14f;
    private const float Lift = 20f;

    private static readonly FieldInfo ContainerField = AccessTools.Field(typeof(AbstractCharacter), "_containerGameObject");
    private static readonly FieldInfo ModelField = AccessTools.Field(typeof(AbstractCharacter), "_characterGameObject");
    private static readonly FieldInfo DistanceField = AccessTools.Field(typeof(CharacterMover), "_distance");
    private static readonly FieldInfo TargetAngleField = AccessTools.Field(typeof(CharacterMover), "_targetAngle");
    internal static readonly FieldInfo CapsuleHeightField = AccessTools.Field(typeof(AbstractCharacter), "_originalCapsuleHeight");
    private static readonly MethodInfo StartMovingMethod = AccessTools.Method(typeof(CharacterMover), "StartMoving");
    private static readonly HashSet<string> SeenClips = new();
    private static readonly List<FighterDoll> Alive = new();

    internal static List<FighterDoll> Dolls => Alive;

    internal static int Count => Alive.Count;

    [HarmonyPostfix, HarmonyPatch(typeof(AbstractCharacter), "SetCharacterGameObject")]
    private static void AfterGameObject(AbstractCharacter __instance)
    {
        if (!Plugin.FlashFight || !Dollable(__instance)) return;
        var character = __instance;
        try { Veil(character); }
        catch (Exception ex) { Plugin.Log.LogError("[combat] hide 3D: " + ex); }
        MainThread.Post(() =>
        {
            try { Attach(character); }
            catch (Exception ex) { Plugin.Log.LogError("[combat] " + ex); }
        });
    }

    internal static string HandOf(AnimationItem item)
    {
        var group = item?.Group;
        if (group == null) return null;
        switch (group.actionType)
        {
            case ActionType.LEFTHANDKICK:
                return "_left";
            case ActionType.RIGHTHANDKICK:
            case ActionType.RIPOSTE:
                return "_right";
            default:
                return null;
        }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AbstractCharacter), "PlayDeathAnimation")]
    private static void AfterDeath(AbstractCharacter __instance)
    {
        if (Plugin.FlashFight && !FlashQueue.DeathCall) return;
        var doll = DollOf(__instance);
        if (doll != null) doll.Die();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AbstractCharacter), "PlayRiseAnimation")]
    private static void AfterRise(AbstractCharacter __instance)
    {
        var doll = DollOf(__instance);
        if (doll != null) doll.Rise();
    }

    private static readonly HashSet<int> Summoned = new();
    private static readonly HashSet<int> SummonRaces = new() { 100, 227, 234, 300, 301, 302, 310, 311, 312 };
    private static bool _summonRacesRead;

    private static string SummonRacesFile => Path.Combine(BepInEx.Paths.CachePath, "NewAge2D", "player-summons.txt");

    private static bool SummonRace(int race)
    {
        if (!_summonRacesRead)
        {
            _summonRacesRead = true;
            try
            {
                if (File.Exists(SummonRacesFile))
                    foreach (string line in File.ReadAllLines(SummonRacesFile))
                        if (int.TryParse(line.Trim(), out int known)) SummonRaces.Add(known);
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[summon] summon races: " + ex.Message); }
        }
        return SummonRaces.Contains(race);
    }

    private static void LearnSummonRace(int race)
    {
        if (SummonRace(race) || ClipFor(race) == null) return;
        SummonRaces.Add(race);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SummonRacesFile));
            File.WriteAllLines(SummonRacesFile, SummonRaces.OrderBy(one => one).Select(one => one.ToString()));
        }
        catch (Exception ex) { Plugin.Log.LogWarning("[summon] summon races: " + ex.Message); }
        if (Trace.On) Trace.Write($"summon: race {race} remembered as summoned, such creatures are drawn in Flash also when joining a running fight");
    }
    private static Dictionary<int, string> _clips;

    [HarmonyPrefix, HarmonyPatch(typeof(CombatController), "OnSummonCreatureResponse")]
    private static void BeforeSummon(object msg)
    {
        if (!(msg is Transport.Messages.Responses.Combat.SummonCreatureResponseMessage message) || !message.Bot) return;
        var combat = Combat();
        bool byPlayer = combat != null && combat.Characters.Values.Any(character => character is PlayerCharacter && character.Team == message.Team);
        if (!byPlayer)
        {
            if (Trace.On) Trace.Write($"summon: creature {message.UserId}, race {message.Race}, model {message.AssetBundle}, team {message.Team} - no players in this team, so it is a monster, not a summon: stays 3D");
            return;
        }
        Summoned.Add(message.UserId);
        LearnSummonRace(message.Race);
        if (combat?.MyCharacter != null && combat.MyCharacter.Team == message.Team) SummonWarm.Summoned(message.Race);
        if (Trace.On) Trace.Write($"summon: creature {message.UserId}, race {message.Race}, model {message.AssetBundle}, team {message.Team}, summoned by a player, Flash clip {ClipFor(message.Race) ?? "none, stays 3D"}");
    }

    internal static string ClipFor(int race)
    {
        if (_clips == null)
        {
            _clips = new Dictionary<int, string>();
            try
            {
                string path = Path.Combine(Plugin.Store?.BundleDir ?? "", "clips.txt");
                if (File.Exists(path))
                    foreach (string line in File.ReadAllLines(path))
                    {
                        int space = line.IndexOf(' ');
                        if (space > 0 && int.TryParse(line.Substring(0, space), out int id)) _clips[id] = line.Substring(space + 1).Trim();
                    }
                if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[summon] Flash clips by race: {_clips.Count}");
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[summon] clip table: " + ex.Message); }
        }
        return _clips.TryGetValue(race, out string clip) ? clip : null;
    }

    private static readonly HashSet<int> FlashRaces = new() { 59 };

    internal static string ClipOf(AbstractCharacter character) =>
        character is BotCharacter && (Summoned.Contains(character.UserId) || SummonRace(character.Race) || FlashRaces.Contains(character.Race))
            ? ClipFor(character.Race) : null;

    internal static bool IsSummoned(AbstractCharacter character) => character != null && Summoned.Contains(character.UserId);

    private static bool Dollable(AbstractCharacter character) =>
        character is PlayerCharacter player ? !string.IsNullOrEmpty(player.Login) : ClipOf(character) != null;

    internal static FighterDoll DollOf(AbstractCharacter character)
    {
        if (character == null) return null;
        foreach (var doll in Alive)
            if (doll != null && ReferenceEquals(doll.Owner, character)) return doll;
        return null;
    }

    internal static string WhoShows(UnityEngine.Object item)
    {
        foreach (var doll in Alive)
            if (doll != null && doll.Shows(item)) return doll.Owner?.Login ?? "?";
        return null;
    }

    internal static void Swap(Sprite old, Sprite fresh)
    {
        foreach (var doll in Alive)
            if (doll != null) doll.Swap(old, fresh);
    }

    private static bool Dolled(CharacterMover mover) =>
        Plugin.FlashFight && mover != null && mover.Owner != null && DollOf(mover.Owner) != null;

    private static readonly FieldInfo MoverField = AccessTools.Field(typeof(AbstractCharacter), "_characterMover");
    private static readonly FieldInfo PathField = AccessTools.Field(typeof(CharacterMover), "_path");
    private static readonly FieldInfo SelectionField = AccessTools.Field(typeof(AbstractCharacter), "_selectionObject");

    [HarmonyPostfix, HarmonyPatch(typeof(AbstractCharacter), "AttachSelection")]
    private static void GroundSelection(AbstractCharacter __instance)
    {
        if (!Plugin.FlashFight || SelectionField == null) return;
        try
        {
            if (!(SelectionField.GetValue(__instance) is GameObject ring) || ring == null) return;
            var layers = SortingLayer.layers;
            int layerId = layers.Length > 0 ? layers[0].id : 0;
            var parts = new List<string>();
            RingMaterials keeper = null;
            foreach (var renderer in ring.GetComponentsInChildren<Renderer>(true))
            {
                var material = renderer.sharedMaterial;
                int queue = material != null ? material.renderQueue : 0;
                parts.Add($"{renderer.GetType().Name} '{renderer.name}' queue {queue} order {renderer.sortingOrder}");
                renderer.sortingLayerID = layerId;
                renderer.sortingOrder = short.MinValue + 2;
                if (queue <= 3000) continue;
                var copy = renderer.material;
                copy.renderQueue = 3000;
                if (keeper == null) keeper = ring.AddComponent<RingMaterials>();
                keeper.Owned.Add(copy);
            }
            var doll = DollOf(__instance);
            int ground = __instance.parent != null ? __instance.parent.gameObject.layer : -1;
            foreach (var projector in ring.GetComponentsInChildren<Projector>(true))
            {
                parts.Add($"Projector '{projector.name}' ignored layers {projector.ignoreLayers}");
                if (doll != null && doll.gameObject.layer != ground) projector.ignoreLayers |= 1 << doll.gameObject.layer;
            }
            if (Trace.On) Trace.Write($"'{NameOf(__instance)}' Unity: selection circle lowered below dolls: {string.Join("; ", parts)}");
        }
        catch (Exception ex) { Plugin.Log.LogWarning("[combat] selection circle: " + ex.Message); }
    }

    internal static float StepSeconds(AbstractCharacter owner)
    {
        if (owner == null || MoverField == null || DistanceField == null) return 0f;
        if (!(MoverField.GetValue(owner) is CharacterMover mover) || mover == null) return 0f;
        return DistanceField.GetValue(mover) is float distance && distance > 0.05f ? distance / 3f : 0f;
    }

    private static bool Paced(CharacterMover mover) => Plugin.FlashSpeed && Dolled(mover);

    [HarmonyPostfix, HarmonyPatch(typeof(CharacterMover), "StartMoving")]
    private static void FlashPace(CharacterMover __instance)
    {
        if (DistanceField == null || __instance.State != MoverState.Walk || !Paced(__instance)) return;
        float seconds = Mathf.Clamp(Plugin.CfgHexSeconds.Value, 0.2f, 5f);
        var owner = __instance.Owner;
        float scale = owner != null && owner.parent != null ? Mathf.Abs(owner.parent.lossyScale.x) : 1f;
        float hex = MathConsts.Sqrt3 * MathConsts.HEX_SIZE * (scale > 0.0001f ? scale : 1f);
        float length = DistanceField.GetValue(__instance) is float measured ? measured : hex;
        float share = Mathf.Clamp(length / hex, 0.05f, 1f);
        DistanceField.SetValue(__instance, 3f * seconds * share);
        if (Trace.On && owner is PlayerCharacter player)
            Trace.Write($"'{player.Login}' Unity: step slowed to {seconds * share:0.00} s per segment ({share:0.00} cell), phase {Combat()?.RoundType}");
    }

    private static string NameOf(AbstractCharacter character) =>
        !string.IsNullOrEmpty(character?.Login) ? character.Login : character?.UserId.ToString() ?? "?";

    private static readonly FieldInfo PathIndexField = AccessTools.Field(typeof(CharacterMover), "_pathIndex");
    private static readonly FieldInfo CurrentTargetField = AccessTools.Field(typeof(CharacterMover), "_currentTarget");
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CharacterMover, Queue<OffsetCoord[]>> PendingPaths = new();

    [HarmonyPrefix, HarmonyPatch(typeof(CharacterMover), "SetPath")]
    private static bool DeferPath(CharacterMover __instance, OffsetCoord[] path)
    {
        if (!Paced(__instance) || PathField == null || PathIndexField == null || CurrentTargetField == null) return true;
        if (__instance.State == MoverState.Idle || PathField.GetValue(__instance) == null) return true;
        PendingPaths.GetValue(__instance, _ => new Queue<OffsetCoord[]>()).Enqueue(path);
        if (Trace.On) Trace.Write($"'{NameOf(__instance.Owner)}' Unity: new path ({(path?.Length ?? 1) - 1} cells) waits for current move to end");
        return false;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CharacterMover), "MakeTarget")]
    private static void TakePendingPath(CharacterMover __instance)
    {
        if (PathField == null || PathIndexField == null || CurrentTargetField == null) return;
        if (!PendingPaths.TryGetValue(__instance, out var pending) || pending.Count == 0) return;
        var current = PathField.GetValue(__instance) as OffsetCoord[];
        int index = PathIndexField.GetValue(__instance) is int value ? value : 0;
        if (current != null && index < current.Length) return;
        var next = pending.Dequeue();
        if (next == null || next.Length < 2) return;
        if (current != null && CurrentTargetField.GetValue(__instance) is Vector3 reached && __instance.Owner != null)
            __instance.Owner.position = reached;
        PathField.SetValue(__instance, next);
        PathIndexField.SetValue(__instance, 1);
        if (Trace.On) Trace.Write($"'{NameOf(__instance.Owner)}' Unity: move reached cell, deferred path started ({next.Length - 1} cells)");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CharacterMover), "Reset")]
    private static void ForgetPath(CharacterMover __instance)
    {
        if (PendingPaths.TryGetValue(__instance, out var pending)) pending.Clear();
        if (!Plugin.FlashFight || PathField == null || PathField.GetValue(__instance) == null) return;
        PathField.SetValue(__instance, null);
        if (Trace.On) Trace.Write($"'{NameOf(__instance.Owner)}' Unity: old path cleared on move to cell");
    }

    [HarmonyPrefix, HarmonyPatch(typeof(AbstractCharacter), "MoveTo")]
    private static bool ShortPath(AbstractCharacter __instance, List<OffsetCoord> path)
    {
        if (!Plugin.FlashFight || (path != null && path.Count >= 2)) return true;
        try
        {
            if (Trace.On) Trace.Write($"'{NameOf(__instance)}' Unity: route not found (points {path?.Count ?? 0}), moved to cell at once");
            __instance.ValidateGameObjectPosition(false);
            DollOf(__instance)?.Jump("route not found");
        }
        catch (Exception ex) { Plugin.Log.LogError("[combat] move without route: " + ex); }
        return false;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CombatData), "CharacterTeleported")]
    private static void AfterTeleport(CombatData __instance, int characterId)
    {
        if (!Plugin.FlashFight || !__instance.Characters.TryGetValue(characterId, out var character)) return;
        if (Trace.On) Trace.Write($"'{NameOf(character)}' Unity: teleport to cell {character.HexGridPosition?.clientX},{character.HexGridPosition?.clientY}");
        var doll = DollOf(character);
        if (doll != null && !doll.Hold.HasValue) doll.Jump("teleport");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CombatData), "CharacterMoved")]
    private static void AfterMove(CombatData __instance, int characterId, bool decreaseAp)
    {
        if (!Trace.On || !Plugin.FlashFight || !__instance.Characters.TryGetValue(characterId, out var character)) return;
        Trace.Write($"'{NameOf(character)}' Unity: move to cell {character.HexGridPosition?.clientX},{character.HexGridPosition?.clientY}, phase {__instance.RoundType}, {(decreaseAp ? "for move points" : "without move points")}");
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CharacterMover), "State", MethodType.Setter)]
    private static void TraceState(CharacterMover __instance, MoverState value)
    {
        if (!Trace.On || !Dolled(__instance) || __instance.State == value) return;
        Trace.Write($"'{NameOf(__instance.Owner)}' Unity: step {__instance.State} → {value}");
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AbstractCharacter), "RotateTo")]
    private static void AfterRotateTo(AbstractCharacter __instance)
    {
        if (!Plugin.FlashFight) return;
        DollOf(__instance)?.GameTurned();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(CharacterMover), "StartRotating")]
    private static void SnapTurn(CharacterMover __instance)
    {
        if (!Dolled(__instance)) return;
        var state = __instance.State;
        if (state != MoverState.RotateLeft && state != MoverState.RotateRight) return;
        var owner = __instance.Owner;
        if (owner == null || TargetAngleField == null || StartMovingMethod == null) return;
        try
        {
            int angle = (int)TargetAngleField.GetValue(__instance);
            var euler = owner.rotation.eulerAngles;
            euler.y = angle;
            owner.rotation = Quaternion.Euler(euler);
            var animator = owner.CharacterAnimator;
            if (animator != null)
            {
                animator.SetBool("turn_left", false);
                animator.SetBool("turn_right", false);
            }
            StartMovingMethod.Invoke(__instance, null);
        }
        catch (Exception ex) { Plugin.Log.LogError("[combat] turn: " + ex); }
    }

    internal static ICombatData Combat()
    {
        try { return Controllers.User?.CombatData; }
        catch { return null; }
    }

    private static void Attach(AbstractCharacter player)
    {
        if (!player.Initialized) return;
        var combat = Combat();
        if (combat == null || !combat.Characters.TryGetValue(player.UserId, out var known) || !ReferenceEquals(known, player)) return;
        var container = ContainerField.GetValue(player) as GameObject;
        if (container == null) return;

        var child = container.transform.Find(DollName);
        var doll = child != null ? child.GetComponent<FighterDoll>() : null;
        if (doll != null && !ReferenceEquals(doll.Owner, player))
        {
            if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] container '{player.Login}' taken by doll '{doll.Owner?.Login}', removing it");
            if (Trace.On) Trace.Write($"'{player.Login}' container taken by doll '{doll.Owner?.Login}', foreign doll removed");
            child.name = DollName + ".old";
            UnityEngine.Object.Destroy(child.gameObject);
            doll = null;
        }
        if (doll == null)
        {
            var go = new GameObject(DollName);
            go.transform.SetParent(container.transform, false);
            go.layer = container.layer;
            doll = go.AddComponent<FighterDoll>();
            doll.Init(player, container, ClipOf(player));
            Alive.Add(doll);
            if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] doll for '{player.Login}' (id {player.UserId})");
        }
        else if (Trace.On) Trace.Write($"'{player.Login}' model recreated by game, same doll");
        doll.Refresh();
        SpellFx.Prewarm();
        FlashNumbers.Prewarm();
    }

    private static float _emptySince;
    private static bool _crowd;
    internal const int CrowdSize = 25;

    internal static bool Crowd
    {
        get
        {
            if (_crowd) return true;
            var combat = Combat();
            if (combat == null || combat.Characters == null || combat.Characters.Count < CrowdSize) return false;
            _crowd = true;
            if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] big fight: {combat.Characters.Count} fighters, lighter frames and calmer drawing order");
            if (Trace.On) Trace.Write($"big fight: {combat.Characters.Count} fighters, frame scale {Plugin.CombatScale:0.##}, live stance and mirrored looks drawn last, 3D model kept hidden up to 10 s");
            return true;
        }
    }

    internal static void Calm() => _crowd = false;

    internal static void Forget(FighterDoll doll)
    {
        Alive.Remove(doll);
        if (Alive.Count == 0) { _emptySince = Time.unscaledTime; _crowd = false; }
    }

    private static readonly Dictionary<AbstractCharacter, (List<Renderer> Renderers, float At)> Veils = new();

    private static void Veil(AbstractCharacter player)
    {
        if (Combat() == null || CombatView.Get() == null) return;
        var model = Model(player);
        if (model == null) return;
        var list = Veils.TryGetValue(player, out var known) ? known.Renderers : new List<Renderer>();
        int before = list.Count;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled) continue;
            renderer.enabled = false;
            list.Add(renderer);
        }
        Veils[player] = (list, Time.unscaledTime);
        if (Trace.On) Trace.Write($"'{player.Login}' game created 3D model, renderers hidden {list.Count - before}");
    }

    private static float _sortAt;
    private static readonly Dictionary<AbstractCharacter, (UnityEngine.Object Model, Renderer[] Renderers)> Sorted = new();
    private static readonly HashSet<AbstractCharacter> Traced = new();
    private static readonly Dictionary<Renderer, int> Original = new();

    private static void Unsort()
    {
        foreach (var pair in Original)
            if (pair.Key != null) pair.Key.sortingOrder = pair.Value;
        Original.Clear();
        Sorted.Clear();
        Traced.Clear();
    }

    private static void SortModels()
    {
        if (!Plugin.FlashFight)
        {
            if (Original.Count > 0 || Sorted.Count > 0) Unsort();
            return;
        }
        if (Time.unscaledTime < _sortAt) return;
        _sortAt = Time.unscaledTime + 0.25f;
        var combat = Combat();
        var location = CombatView.Get();
        var eye = location != null ? location.CombatCamera : null;
        if (combat == null || eye == null)
        {
            Unsort();
            return;
        }
        foreach (var character in Sorted.Keys.ToList())
            if (character == null || !combat.Characters.ContainsValue(character)) Sorted.Remove(character);
        foreach (var character in combat.Characters.Values)
        {
            if (character == null || !character.Initialized || DollOf(character) != null) continue;
            var model = Model(character);
            if (model == null) continue;
            if (!Sorted.TryGetValue(character, out var known) || !ReferenceEquals(known.Model, model))
            {
                known = (model, model.GetComponentsInChildren<Renderer>(true));
                Sorted[character] = known;
            }
            var ring = SelectionField?.GetValue(character) as GameObject;
            int order = Layer(eye, character.position, character.HexGridPosition);
            int changed = 0;
            foreach (var renderer in known.Renderers)
            {
                if (renderer == null || renderer.sortingOrder == order) continue;
                if (ring != null && renderer.transform.IsChildOf(ring.transform)) continue;
                if (!Original.ContainsKey(renderer)) Original[renderer] = renderer.sortingOrder;
                renderer.sortingOrder = order;
                changed++;
            }
            if (changed > 0 && Trace.On && Traced.Add(character))
                Trace.Write($"'{NameOf(character)}' 3D model without doll: {changed} renderers get depth order {order}, as dolls");
        }
    }

    internal static List<Renderer> TakeVeil(AbstractCharacter character)
    {
        if (character == null || !Veils.TryGetValue(character, out var veil)) return null;
        Veils.Remove(character);
        return veil.Renderers;
    }

    private static void Unveil(AbstractCharacter player)
    {
        var list = TakeVeil(player);
        if (list == null) return;
        foreach (var renderer in list)
            if (renderer != null) renderer.enabled = true;
    }

    internal static bool AllReady()
    {
        var combat = Combat();
        if (combat == null) return false;
        int seen = 0;
        foreach (var character in combat.Characters.Values)
        {
            if (character == null || !character.Initialized) continue;
            seen++;
            if (!Plugin.FlashFight || !(character is PlayerCharacter player) || string.IsNullOrEmpty(player.Login)) continue;
            var doll = DollOf(player);
            if (doll == null || !doll.Warm) return false;
        }
        return seen > 0;
    }

    internal static void Tick()
    {
        TopBars.Tick();
        FlashQueue.Tick();
        FlashTeleport.Tick();
        FlashNumbers.Tick();
        SpellMarks.Tick();
        StunStars.Tick();
        SummonWarm.Tick();
        SortModels();
        WatchClash();
        if (Veils.Count > 0)
        {
            foreach (var player in Veils.Keys.ToList())
            {
                if (player == null)
                {
                    Veils.Remove(player);
                    continue;
                }
                if (Plugin.FlashFight && (DollOf(player) != null || Time.unscaledTime - Veils[player].At < (Crowd ? 10f : 3f))) continue;
                Unveil(player);
                if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] '{player.Login}': no doll, 3D model restored");
                if (Trace.On) Trace.Write($"'{player.Login}' 3D model RESTORED: doll did not appear within {(Crowd ? 10 : 3)} s");
            }
        }
        if (Alive.Count > 0 || _emptySince <= 0f || Time.unscaledTime - _emptySince < 180f) return;
        _emptySince = 0f;
        SpellFx.Reset();
        Summoned.Clear();
    }

    internal static int Layer(Camera eye, Vector3 point, OffsetCoord spot)
    {
        if (eye == null) return 0;
        float depth = -Vector3.Dot(point - eye.transform.position, eye.transform.forward);
        int step = Mathf.Clamp(Mathf.RoundToInt(depth * 20f), -1800, 1800);
        return step * 16 + Side(spot) * 4;
    }

    private static int Side(OffsetCoord spot)
    {
        if (spot == null) return 0;
        int side = spot.clientX % 4;
        return side < 0 ? side + 4 : side;
    }

    private static float _clashAt;
    private static readonly HashSet<string> Clashes = new HashSet<string>();
    private static readonly HashSet<string> ClashesNow = new HashSet<string>();

    private static void WatchClash()
    {
        if (!Trace.On || Alive.Count < 2 || Time.unscaledTime < _clashAt) return;
        _clashAt = Time.unscaledTime + 5f;
        ClashesNow.Clear();
        for (int i = 0; i < Alive.Count; i++)
            for (int j = i + 1; j < Alive.Count; j++)
            {
                var one = Alive[i];
                var two = Alive[j];
                if (one == null || two == null) continue;
                int first = one.SortingOrder;
                int second = two.SortingOrder;
                if (Mathf.Abs(first - second) >= 16) continue;
                if (first == second)
                {
                    int a = one.Owner?.UserId ?? 0, b = two.Owner?.UserId ?? 0;
                    if (Seen($"{Math.Min(a, b)} {Math.Max(a, b)} ="))
                        Trace.Write($"'{one.Owner?.Login}' and '{two.Owner?.Login}' share draw order {first} - Unity decides which is on top");
                    continue;
                }
                var top = first > second ? one : two;
                var under = first > second ? two : one;
                if (Seen($"{top.Owner?.UserId} {under.Owner?.UserId} >"))
                    Trace.Write($"'{top.Owner?.Login}' over '{under.Owner?.Login}': same depth, order {first} and {second}");
            }
        Clashes.Clear();
        Clashes.UnionWith(ClashesNow);
    }

    private static bool Seen(string key)
    {
        ClashesNow.Add(key);
        return !Clashes.Contains(key);
    }

    internal static void TowardEye(Camera eye, Vector3 point, float weight, out Vector3 shift, out float near)
    {
        shift = Vector3.zero;
        near = 1f;
        float bias = Mathf.Clamp(Plugin.CfgDepthBias.Value, 0f, 3f) * Mathf.Clamp01(weight);
        if (bias <= 0f) return;
        if (eye.orthographic)
        {
            float depth = Vector3.Dot(point - eye.transform.position, eye.transform.forward);
            float lift = Field.Active ? Mathf.Clamp(depth - eye.nearClipPlane - 1f, bias, Lift) * Mathf.Clamp01(weight) : bias;
            shift = -eye.transform.forward * Mathf.Max(bias, lift);
            return;
        }
        var ray = point - eye.transform.position;
        float distance = ray.magnitude;
        if (distance < bias + 0.5f) return;
        shift = ray * (-bias / distance);
        near = (distance - bias) / distance;
    }

    internal static void HotSequences(HashSet<string> hot)
    {
        foreach (var doll in Alive)
            if (doll != null) doll.AddHot(hot);
        foreach (string look in SummonWarm.Kept)
        {
            hot.Add(FrameCache.SequenceKey(look, "stop"));
            hot.Add(FrameCache.SequenceKey(look, "move"));
        }
    }

    internal static void ClearAll()
    {
        foreach (var doll in Alive.ToArray())
            if (doll != null) UnityEngine.Object.Destroy(doll.gameObject);
        Alive.Clear();
        foreach (var player in Veils.Keys.ToList()) Unveil(player);
        Unsort();
        FrameCache.Clear();
    }

    internal static GameObject Model(AbstractCharacter character) => ModelField.GetValue(character) as GameObject;

    internal static string LabelFor(string clip, AbstractCharacter owner, string hand, out bool loop, out int rank)
    {
        string name = (clip ?? "").ToLowerInvariant();
        loop = false;
        string label;
        if (name.StartsWith("death") || name.StartsWith("die") || name.StartsWith("dead")) { label = "die"; rank = 5; }
        else if (name.StartsWith("heal")) { label = "healing"; rank = 4; }
        else if (name.StartsWith("cast") || name.StartsWith("magic")) { label = "cast"; rank = 4; }
        else if (name.StartsWith("attack")) { label = owner is PlayerCharacter player ? WeaponLabel(player, hand, name) : "fight" + (hand ?? (name == "attack8" ? "_left" : "_right")); rank = 4; }
        else if (name.StartsWith("run") || name.StartsWith("walk") || name.StartsWith("move")) { loop = true; label = "move"; rank = 2; }
        else { loop = true; label = "stop"; rank = name.Length == 0 || name.StartsWith("idle") ? 0 : 1; }

        if (Plugin.CfgVerbose.Value && name.Length > 0 && SeenClips.Add(name))
            Plugin.Log.LogInfo($"[combat] animator clip '{clip}' → label {label}");
        return label;
    }

    internal static bool BothHands(PlayerCharacter owner)
    {
        var right = owner.RightHandWeapon;
        var left = owner.LeftHandWeapon;
        return right != null && right.ThingSubType != EThingSubType.SHIELD
            && left != null && left.ThingSubType != EThingSubType.SHIELD;
    }

    internal static string WeaponLabel(PlayerCharacter owner, string hand) => WeaponLabel(owner, hand, null);

    internal static string WeaponLabel(PlayerCharacter owner, string hand, string clip)
    {
        var weapon = WeaponOf(owner, hand, out string side);
        return Family(weapon, clip) + side;
    }

    internal static Weapon WeaponOf(PlayerCharacter owner, string hand, out string side)
    {
        side = hand;
        if (side == "_left") return owner.LeftHandWeapon;
        if (side == "_right") return owner.RightHandWeapon;
        side = "_right";
        var weapon = owner.RightHandWeapon;
        if (weapon == null || weapon.ThingSubType == EThingSubType.SHIELD)
        {
            var left = owner.LeftHandWeapon;
            if (left != null && left.ThingSubType != EThingSubType.SHIELD)
            {
                weapon = left;
                side = "_left";
            }
        }
        return weapon;
    }

    private static string Family(Weapon weapon, string clip)
    {
        if (clip == "attack7") return "bow";
        if (clip == "attack10") return "spear";
        if (weapon == null) return "fight";
        switch (weapon.ThingSubType)
        {
            case EThingSubType.BOW:
                return "bow";
            case EThingSubType.SPEAR_TWO_HAND_SPLIT:
            case EThingSubType.SPEAR_TWO_HAND_CUT:
                return "spear";
            case EThingSubType.DAGGER:
            case EThingSubType.KNUCKLEDUSTER:
                return "kinjal";
            case EThingSubType.AXE_TWO_HAND:
            case EThingSubType.SWORD_TWO_HAND:
            case EThingSubType.HAMMER_TWO_HAND:
            case EThingSubType.STAFF:
                return "axe";
            case EThingSubType.SHIELD:
                return "kinjal";
            default:
                return "sword";
        }
    }

    internal static string Mirror(string label)
    {
        if (label == null) return null;
        if (label.EndsWith("_left", StringComparison.Ordinal)) return label.Substring(0, label.Length - 5) + "_right";
        if (label.EndsWith("_right", StringComparison.Ordinal)) return label.Substring(0, label.Length - 6) + "_left";
        return label;
    }

    internal static bool FacesLeft(string look) => look != null && look.Contains("/L|");

    internal static string Describe(Weapon weapon) => weapon == null ? "-" : weapon.ThingSubType.ToString();

    private static Sprite _shade;

    internal static Sprite ShadeSprite
    {
        get
        {
            if (_shade != null) return _shade;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float t = Mathf.Clamp01(1f - d);
                    float alpha = t * t * (3f - 2f * t);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _shade = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
            return _shade;
        }
    }
}
