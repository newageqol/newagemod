using UnityEngine;

namespace NewAge2D;

internal static class FrameCache
{
    private const int Cap = 30000;

    private static readonly Dictionary<Sprite, Silhouette> Shapes = new();

    internal static Silhouette ShapeOf(Sprite sprite) => sprite != null && Shapes.TryGetValue(sprite, out var shape) ? shape : null;

    private sealed class Batch
    {
        public string Look;
        public string Label;
        public string Sequence;
        public List<DollPicture> Frames;
        public float Ppu;
        public Action Done;
        public int Next;
        public int Generation;
        public int[] Map;
        public long Queued;
        public long Began;
    }

    private static readonly Queue<Batch> Batches = new();
    private static readonly Queue<Batch> Later = new();

    private static readonly Dictionary<string, Sprite> Sprites = new();
    private static readonly Dictionary<string, string> Owner = new();
    private static readonly LinkedList<string> Order = new();
    private static readonly Dictionary<string, LinkedListNode<string>> Nodes = new();
    private static readonly HashSet<string> Ready = new();
    private static readonly HashSet<string> Pending = new();
    private static readonly Dictionary<string, float> Stops = new();
    private static readonly Dictionary<string, float> Heads = new();
    private static readonly Dictionary<string, float> Hits = new();
    private static readonly Dictionary<string, Dictionary<string, LabelRange>> Labels = new();
    private static readonly Dictionary<string, double> Rates = new();
    private static readonly Dictionary<string, int> Counts = new();
    private static readonly Dictionary<string, int[]> Maps = new();
    private static readonly Dictionary<string, List<int>> Growing = new();
    private static readonly Dictionary<string, List<string>> Keys = new();
    private static readonly Dictionary<string, long> Used = new();
    private static long _use;
    private static readonly List<UnityEngine.Object> Doomed = new();

    internal static int Generation { get; private set; }

    internal static bool Busy => Batches.Count > 0 || Later.Count > 0;

    private const int KeyCap = 32768;
    private static readonly Dictionary<(string, string), string> SequenceKeys = new();
    private static readonly Dictionary<(string, string, int), string> FrameKeys = new();

    internal static string SequenceKey(string look, string label)
    {
        if (look == null || label == null) return look + "|" + label;
        lock (SequenceKeys)
        {
            if (SequenceKeys.TryGetValue((look, label), out string key)) return key;
            if (SequenceKeys.Count >= KeyCap) SequenceKeys.Clear();
            key = look + "|" + label;
            SequenceKeys[(look, label)] = key;
            return key;
        }
    }

    internal static string FrameKey(string look, string label, int frame)
    {
        if (look == null || label == null) return look + "#" + label + ":" + frame;
        lock (FrameKeys)
        {
            if (FrameKeys.TryGetValue((look, label, frame), out string key)) return key;
            if (FrameKeys.Count >= KeyCap) FrameKeys.Clear();
            key = look + "#" + label + ":" + frame;
            FrameKeys[(look, label, frame)] = key;
            return key;
        }
    }

    internal static bool HasSequence(string sequence) => Ready.Contains(sequence);

    internal static bool IsPending(string sequence) => Pending.Contains(sequence);

    internal static string StateOf(string sequence) => Ready.Contains(sequence) ? "ready" : Pending.Contains(sequence) ? "drawing" : "not ordered";

    internal static bool BeginSequence(string sequence) => !Ready.Contains(sequence) && Pending.Add(sequence);

    internal static void EndSequence(string sequence, bool ready)
    {
        Pending.Remove(sequence);
        Growing.Remove(sequence);
        if (!ready) return;
        Ready.Add(sequence);
    }

    internal static void SetCount(string sequence, int count) => Counts[sequence] = count;

    internal static int CountOf(string sequence) => Counts.TryGetValue(sequence, out int count) ? count : 0;

    internal static int Source(string sequence, int frame) =>
        Growing.TryGetValue(sequence, out var grown) ? (frame >= 0 && frame < grown.Count ? grown[frame] : frame)
        : Maps.TryGetValue(sequence, out var map) && frame >= 0 && frame < map.Length ? map[frame] : frame;

    internal static int Grown(string sequence) => Growing.TryGetValue(sequence, out var grown) ? grown.Count : 0;

    internal static void Append(string look, string label, string sequence, int index, bool again, DollPicture picture, float ppu)
    {
        if (!Growing.TryGetValue(sequence, out var grown)) Growing[sequence] = grown = new List<int>();
        if (index != grown.Count) return;
        if (again && index > 0)
        {
            grown.Add(grown[index - 1]);
            return;
        }
        Put(FrameKey(look, label, index), sequence, picture, ppu);
        grown.Add(index);
    }

    internal static void Seal(string sequence)
    {
        if (Growing.TryGetValue(sequence, out var grown))
        {
            Maps[sequence] = grown.ToArray();
            SetCount(sequence, grown.Count);
        }
        EndSequence(sequence, grown != null);
    }

    private static int[] BuildMap(List<DollPicture> frames)
    {
        var map = new int[frames.Count];
        for (int i = 0; i < frames.Count; i++)
        {
            map[i] = i;
            for (int j = 0; j < i; j++)
                if (ReferenceEquals(frames[i], frames[j])) { map[i] = map[j]; break; }
        }
        return map;
    }

    internal static Dictionary<string, LabelRange> LabelsFor(string look) =>
        look != null && Labels.TryGetValue(look, out var known) ? known : null;

    internal static double RateFor(string look) => Rates.TryGetValue(look, out double rate) && rate > 1 ? rate : 20.0;

    internal static void Remember(string look, Dictionary<string, LabelRange> labels, double rate)
    {
        if (labels != null && !Labels.ContainsKey(look)) Labels[look] = labels;
        if (rate > 1 && !Rates.ContainsKey(look)) Rates[look] = rate;
    }

    internal static void SetStop(string look, float pixels)
    {
        if (look != null && pixels > 0f) Stops[look] = pixels;
    }

    internal static float StopPixels(string look) => look != null && Stops.TryGetValue(look, out float pixels) ? pixels : 0f;

    internal static void SetHead(string look, float pixels)
    {
        if (look != null && !float.IsNaN(pixels)) Heads[look] = pixels;
    }

    internal static float HeadPixels(string look) => look != null && Heads.TryGetValue(look, out float pixels) ? pixels : 0f;

    internal static void SetHit(string sequence, float share)
    {
        if (sequence != null && !float.IsNaN(share)) Hits[sequence] = Mathf.Clamp(share, 0.3f, 0.6f);
    }

    internal static float HitShare(string sequence) => sequence != null && Hits.TryGetValue(sequence, out float share) ? share : 0.55f;

    internal static void Store(string look, string label, string sequence, List<DollPicture> frames, float ppu, Action done, bool urgent = true)
    {
        (urgent ? Batches : Later).Enqueue(new Batch
        {
            Look = look, Label = label, Sequence = sequence, Frames = frames, Ppu = ppu, Done = done,
            Generation = Generation, Queued = System.Diagnostics.Stopwatch.GetTimestamp(),
        });
    }

    internal static bool Hurry(string sequence)
    {
        if (Later.Count == 0) return false;
        Batch found = null;
        foreach (var batch in Later)
        {
            if (batch.Sequence != sequence) continue;
            found = batch;
            break;
        }
        if (found == null) return false;
        var rest = Later.Where(batch => !ReferenceEquals(batch, found)).ToList();
        Later.Clear();
        foreach (var batch in rest) Later.Enqueue(batch);
        Batches.Enqueue(found);
        return true;
    }

    private static int Remaining()
    {
        int left = 0;
        foreach (var batch in Batches) left += batch.Frames.Count - batch.Next;
        foreach (var batch in Later) left += batch.Frames.Count - batch.Next;
        return left;
    }

    private static readonly Dictionary<string, long> Sizes = new();
    private const float MipBias = -0.5f;

    private static long _bytes;

    private static float _spilledAt;

    private static int _evicted;

    internal static string Stats()
    {
        string line = $"urgent {Batches.Count}, later {Later.Count}, frames left {Remaining()}, sprites {Sprites.Count}, video memory {_bytes / 1048576.0:0} MB";
        if (_evicted > 0) line += $", evicted over the limit of {Cap} frames: {_evicted}";
        _evicted = 0;
        return line;
    }

    private static long Ms(long from, long to) => (to - from) * 1000 / System.Diagnostics.Stopwatch.Frequency;

    private static void Bury()
    {
        if (Doomed.Count == 0) return;
        foreach (var item in Doomed)
        {
            if (item == null) continue;
            if (Trace.On && item is Sprite)
            {
                string who = Fighters.WhoShows(item);
                if (who != null) Trace.Write($"'{who}' destroying a sprite that is on screen now");
            }
            UnityEngine.Object.Destroy(item);
        }
        Doomed.Clear();
    }

    private const double CalmMs = 2.5;
    private const double MostMs = 8.0;
    private const double VeiledMs = 24.0;

    private static double Budget()
    {
        if (Preloader._preloader is Preloader veil && veil != null) return VeiledMs;
        return Math.Min(MostMs, Math.Max(CalmMs, Time.unscaledDeltaTime * 250.0));
    }

    internal static void Tick()
    {
        Bury();
        if (Batches.Count == 0 && Later.Count == 0) return;
        long until = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(Budget() * System.Diagnostics.Stopwatch.Frequency / 1000.0);
        while (System.Diagnostics.Stopwatch.GetTimestamp() < until)
        {
            var queue = Batches.Count > 0 ? Batches : Later.Count > 0 ? Later : null;
            if (queue == null) return;
            var batch = queue.Peek();
            if (batch.Generation != Generation)
            {
                queue.Dequeue();
                continue;
            }
            if (batch.Map == null)
            {
                batch.Map = BuildMap(batch.Frames);
                Maps[batch.Sequence] = batch.Map;
            }
            if (batch.Began == 0) batch.Began = System.Diagnostics.Stopwatch.GetTimestamp();
            while (batch.Next < batch.Frames.Count && System.Diagnostics.Stopwatch.GetTimestamp() < until)
            {
                if (batch.Map[batch.Next] == batch.Next)
                    Put(FrameKey(batch.Look, batch.Label, batch.Next), batch.Sequence, batch.Frames[batch.Next], batch.Ppu);
                batch.Next++;
            }
            if (batch.Next < batch.Frames.Count) return;
            queue.Dequeue();
            SetCount(batch.Sequence, batch.Frames.Count);
            EndSequence(batch.Sequence, true);
            if (Trace.On)
            {
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                Trace.Write($"uploaded {batch.Label} look {Trace.Look(batch.Look)}: frames {batch.Frames.Count}, waited for upload {Ms(batch.Queued, batch.Began)} ms, upload {Ms(batch.Began, now)} ms, queue {(queue == Batches ? "urgent" : "late")}");
            }
            try { batch.Done?.Invoke(); }
            catch (Exception ex) { Plugin.Log.LogError("[frames] " + ex); }
        }
    }

    internal static bool TryGet(string key, out Sprite sprite)
    {
        if (!Sprites.TryGetValue(key, out sprite)) return false;
        if (sprite == null)
        {
            Drop(key);
            return false;
        }
        var node = Nodes[key];
        Order.Remove(node);
        Order.AddLast(node);
        if (Owner.TryGetValue(key, out string sequence)) Used[sequence] = ++_use;
        return true;
    }

    internal static Sprite Put(string key, string sequence, DollPicture picture, float pixelsPerUnit)
    {
        bool packed = picture.Dxt != null;
        bool raw = !packed && picture.Raw;
        bool mips = packed ? picture.Mips > 1 : raw;
        var texture = new Texture2D(picture.Width, picture.Height, packed ? TextureFormat.DXT5 : TextureFormat.RGBA32, mips)
        {
            filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        if (mips) texture.mipMapBias = MipBias;
        if (packed) Upload(texture, picture);
        else texture.SetPixelData(picture.Rgba, 0);
        if (!packed && !raw && Plugin.CfgCompress.Value && picture.Width % 4 == 0 && picture.Height % 4 == 0) texture.Compress(false);
        texture.Apply(raw, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, picture.Width, picture.Height),
            new Vector2(picture.PivotX, picture.PivotY), pixelsPerUnit, 0, SpriteMeshType.FullRect);
        var shape = picture.Shape ?? Silhouette.From(picture);
        if (shape != null) Shapes[sprite] = shape;
        Sprites.TryGetValue(key, out var previous);
        Drop(key, Owner.TryGetValue(key, out string was) && was == sequence);
        Sprites[key] = sprite;
        long size = packed ? (picture.DxtSize > 0 ? picture.DxtSize : picture.Dxt.Length) : picture.Rgba.Length + (raw ? picture.Rgba.Length / 3 : 0);
        if (packed && picture.Pooled)
        {
            Pixels.Return(picture.Dxt);
            picture.Dxt = null;
        }
        Sizes[key] = size;
        _bytes += size;
        Owner[key] = sequence;
        Nodes[key] = Order.AddLast(key);
        if (!Keys.TryGetValue(sequence, out var kin)) Keys[sequence] = kin = new List<string>();
        kin.Add(key);
        Used[sequence] = ++_use;
        if (previous != null) Fighters.Swap(previous, sprite);
        int evicted = 0;
        while (Order.Count > Cap)
        {
            Drop(Order.First.Value);
            evicted++;
        }
        long budget = Plugin.FrameMemory;
        if (_bytes > budget) Spill(budget);
        _evicted += evicted;
        return sprite;
    }

    private static readonly HashSet<string> Hot = new();

    private static void Spill(long budget)
    {
        long room = budget - budget / 10;
        Hot.Clear();
        Fighters.HotSequences(Hot);
        foreach (var batch in Batches) Hot.Add(batch.Sequence);
        foreach (var batch in Later) Hot.Add(batch.Sequence);
        int spilled = 0;
        int series = 0;
        int forced = 0;
        while (_bytes > room)
        {
            string victim = Victim(skipHot: true) ?? Victim(skipHot: false);
            if (victim == null) break;
            bool needed = Hot.Contains(victim);
            int dropped = DropSequence(victim);
            if (dropped == 0) break;
            if (needed) forced++;
            spilled += dropped;
            series++;
        }
        while (_bytes > room && Order.Count > 1)
        {
            Drop(Order.First.Value);
            spilled++;
        }
        if (spilled > 0 && Trace.On && Time.unscaledTime - _spilledAt > 1f)
        {
            _spilledAt = Time.unscaledTime;
            Trace.Write($"video memory limit {budget / 1048576L} MB: sets evicted {series} (of them needed now {forced}), frames {spilled}, left {_bytes / 1048576.0:0} MB");
        }
    }

    private static string Victim(bool skipHot)
    {
        string victim = null;
        long oldest = long.MaxValue;
        foreach (var pair in Used)
        {
            if (pair.Value >= oldest) continue;
            if (skipHot && (Hot.Contains(pair.Key) || pair.Key.StartsWith("fx/", StringComparison.Ordinal))) continue;
            if (!Keys.TryGetValue(pair.Key, out var kin) || kin.Count == 0) continue;
            oldest = pair.Value;
            victim = pair.Key;
        }
        return victim;
    }

    private static int DropSequence(string sequence)
    {
        if (!Keys.TryGetValue(sequence, out var kin)) return 0;
        int dropped = kin.Count;
        foreach (string key in kin.ToArray()) Drop(key);
        Keys.Remove(sequence);
        Used.Remove(sequence);
        Ready.Remove(sequence);
        Maps.Remove(sequence);
        Counts.Remove(sequence);
        return dropped;
    }

    private static void Upload(Texture2D texture, DollPicture picture)
    {
        if (!picture.Pooled || picture.DxtSize <= 0)
        {
            texture.LoadRawTextureData(picture.Dxt);
            return;
        }
        var pin = System.Runtime.InteropServices.GCHandle.Alloc(picture.Dxt, System.Runtime.InteropServices.GCHandleType.Pinned);
        try { texture.LoadRawTextureData(pin.AddrOfPinnedObject(), picture.DxtSize); }
        finally { pin.Free(); }
    }

    private static void Drop(string key, bool keepSequence = false)
    {
        if (Sizes.TryGetValue(key, out long size))
        {
            _bytes -= size;
            Sizes.Remove(key);
        }
        if (Sprites.TryGetValue(key, out var old))
        {
            if (old != null)
            {
                if (old.texture != null) Doomed.Add(old.texture);
                Doomed.Add(old);
                Shapes.Remove(old);
            }
            Sprites.Remove(key);
        }
        if (Owner.TryGetValue(key, out string sequence))
        {
            if (!keepSequence)
            {
                Ready.Remove(sequence);
                Maps.Remove(sequence);
            }
            if (Keys.TryGetValue(sequence, out var kin))
            {
                kin.Remove(key);
                if (kin.Count == 0)
                {
                    Keys.Remove(sequence);
                    Used.Remove(sequence);
                }
            }
            Owner.Remove(key);
        }
        if (Nodes.TryGetValue(key, out var node))
        {
            Order.Remove(node);
            Nodes.Remove(key);
        }
    }

    internal static void Clear()
    {
        Batches.Clear();
        Later.Clear();
        foreach (string key in Sprites.Keys.ToList()) Drop(key);
        Owner.Clear();
        Ready.Clear();
        Pending.Clear();
        Stops.Clear();
        Heads.Clear();
        Hits.Clear();
        Labels.Clear();
        Rates.Clear();
        Counts.Clear();
        Growing.Clear();
        Maps.Clear();
        Keys.Clear();
        Used.Clear();
        Hot.Clear();
        Generation++;
        Pixels.Clear();
        if (Trace.On) Trace.Write("frame cache fully cleared");
    }
}
