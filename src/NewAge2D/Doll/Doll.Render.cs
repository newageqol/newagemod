using System.Runtime.InteropServices;
using NewAge.Swf;
using NewAge.Swf.Display;
using NewAge.Swf.Skia;
using SkiaSharp;

namespace NewAge2D;

public static partial class Doll
{
    private static DollPicture Rasterize(SwfMovie body, SwfRenderer renderer, MovieClip root, in SwfMatrix matrix, bool pooled = false, bool sharp = true)
    {
        var picture = new DollPicture();
        var bounds = SwfBounds.Measure(body, root, matrix);
        if (bounds.IsEmpty) bounds = new SKRect(0, 0, 1, 1);
        bounds.Inflate(2, 2);

        int width = (Math.Max(1, (int)Math.Ceiling(bounds.Width)) + 3) / 4 * 4;
        int height = (Math.Max(1, (int)Math.Ceiling(bounds.Height)) + 3) / 4 * 4;
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Translate(0, height);
        canvas.Scale(1, -1);
        canvas.Translate(-bounds.Left, -bounds.Top);
        renderer.Draw(canvas, root, matrix);
        canvas.Flush();

        using var pixmap = surface.PeekPixels();
        int size = info.BytesSize;
        picture.Rgba = pooled ? Pixels.Rent(size) : new byte[size];
        picture.Pooled = pooled;
        Marshal.Copy(pixmap.GetPixels(), picture.Rgba, 0, size);
        Paint(picture.Rgba, size);
        if (sharp) Sharpen(picture.Rgba, width, height);

        picture.Width = width;
        picture.Height = height;
        picture.PivotX = -bounds.Left / width;
        picture.PivotY = (height + bounds.Top) / height;
        picture.FrameIndex = root.CurrentFrame;
        return picture;
    }

    private static SwfMovie Body(DollRequest request, SwfStore store, out string error)
    {
        error = null;
        string bodyName = request.Clip ?? BodyFile(request.Race, request.Gender);
        if (bodyName == null)
        {
            error = $"неизвестная раса {request.Race}";
            return null;
        }
        var body = store.Get(bodyName, out string why);
        if (body == null) error = $"нет ролика тела {bodyName}: {why}";
        return body;
    }

    public static DollPicture Render(DollRequest request, SwfStore store)
    {
        var body = Body(request, store, out string error);
        if (body == null) return new DollPicture { Error = error };

        var root = body.CreateRoot();
        var labels = LabelRanges(root.Timeline);
        int stopFrame = labels.TryGetValue("stop", out var stop) ? stop.Start : 0;
        root.GotoAndStop(stopFrame);
        HideBars(root);

        var matrix = new SwfMatrix(request.Scale, 0, 0, request.Scale, 0, 0);
        var naked = SwfBounds.Measure(body, root, matrix);

        int frame = stopFrame;
        if (request.Label != null && labels.TryGetValue(request.Label, out var range))
            frame = range.Start + Math.Clamp(request.Frame, 0, Math.Max(0, range.Count - 1));
        if (frame != stopFrame)
        {
            root.GotoAndStop(frame);
            HideBars(root);
        }

        var outfit = Dress(root, request, store, SwapHands(request));
        using var renderer = new SwfRenderer(body);
        var picture = Rasterize(body, renderer, root, matrix);
        picture.Labels = labels;
        picture.FrameRate = StageRate;
        picture.BodyHeight = naked.Height;
        picture.Notes = outfit.Notes;
        picture.Span = Around(request.Look, root, outfit, matrix, naked);
        Dump(picture, $"window-{request.Race}-{request.Gender}-{request.Wear.Count}-{frame}.png");
        return picture;
    }

    public static DollSequence RenderSequence(DollRequest request, SwfStore store, string label, int kick, bool alive, Action<int, DollPicture> ready = null)
    {
        var sequence = new DollSequence { Label = label };
        var body = Body(request, store, out string error);
        if (body == null)
        {
            sequence.Error = error;
            return sequence;
        }

        var root = body.CreateRoot();
        var labels = LabelRanges(root.Timeline);
        sequence.Labels = labels;
        sequence.FrameRate = StageRate;
        if (!labels.TryGetValue(label, out var range))
        {
            sequence.Error = $"body has no label {label}";
            return sequence;
        }

        int stopFrame = labels.TryGetValue("stop", out var stop) ? stop.Start : 0;
        root.GotoAndStop(stopFrame);
        HideBars(root);
        var matrix = new SwfMatrix(request.Scale, 0, 0, request.Scale, 0, 0);
        sequence.BodyHeight = SwfBounds.Measure(body, root, matrix).Height;
        bool hasHead = FindPart(root, "bp4", matrix, out var head);
        if (hasHead) sequence.HeadX = (float)head.Tx;
        if (FindPart(root, "barInfo", matrix, out var bar)) sequence.BarY = (float)-bar.Ty;
        if (hasHead && label == "stop")
        {
            using var headRenderer = new SwfRenderer(body);
            var probe = Rasterize(body, headRenderer, root, matrix, true);
            sequence.HeadX = HeadCenter(probe, head, request.Scale, sequence.HeadX);
            Release(probe);
        }

        root.GotoAndStop(range.Start);
        HideBars(root);
        var outfit = Dress(root, request, store, SwapHands(request));
        sequence.Notes = outfit.Notes;
        Still(outfit);
        Kick(outfit, kick);
        bool fight = label.StartsWith("fight", StringComparison.Ordinal);
        BotWeapons(root, request.Left, fight);
        root.Play();
        if (label == "stop" && !string.IsNullOrEmpty(DumpDir))
        {
            using var probeRenderer = new SwfRenderer(body);
            Dump(Rasterize(body, probeRenderer, root, matrix), $"combat-{request.Race}-{request.Gender}-{request.Wear.Count}.png");
        }

        int smooth = Math.Clamp(request.Smooth, 1, 4);
        bool loops = label == "move";
        int count = range.Count;
        if (alive && count == 1)
        {
            int cycle = Cycle(root);
            if (cycle > 1)
            {
                count = cycle;
                loops = true;
                sequence.Notes.Add($"{label}: items live {cycle} frames");
            }
        }
        bool live = (alive && loops) || label == "prizuv";
        int step = live ? 1 : smooth;
        sequence.FrameRate *= smooth;
        var previous = new Dictionary<DisplayObject, Pose>();
        var current = new Dictionary<DisplayObject, Pose>();
        var first = new Dictionary<DisplayObject, Pose>();
        var restore = new List<(DisplayObject Layer, Pose Saved)>();

        using var renderer = new SwfRenderer(body);
        sequence.Packer = live && !(request.Dense && count > DenseFrom) ? null : Packer;
        float farthest = float.MaxValue;
        int hitIndex = -1;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                long mark = Now;
                previous.Clear();
                Snapshot(root, previous);
                if (i < range.Count)
                {
                    root.Advance();
                    HideBars(root);
                }
                else AdvanceChildren(root);
                BotWeapons(root, request.Left, false);
                if (!StillDressed(root, outfit))
                {
                    foreach (var (target, _, name, _) in outfit.Attached) target.RemoveAttached(name);
                    outfit = Dress(root, request, store, SwapHands(request));
                    Still(outfit);
                    Kick(outfit, kick);
                    BotWeapons(root, request.Left, fight);
                    sequence.Notes.Add($"frame {range.Start + i}: attach points recreated, dressed again");
                }
                sequence.AdvanceTicks += Now - mark;
                if (step > 1)
                {
                    mark = Now;
                    current.Clear();
                    Snapshot(root, current);
                    sequence.BlendTicks += Now - mark;
                    for (int s = 1; s < smooth; s++)
                    {
                        mark = Now;
                        Blend(root, previous, current, (double)s / smooth, restore);
                        sequence.BlendTicks += Now - mark;
                        Push(sequence, Draw(body, renderer, root, matrix, sequence, labels));
                        mark = Now;
                        Restore(restore);
                        sequence.BlendTicks += Now - mark;
                    }
                }
            }
            else if (step > 1) Snapshot(root, first);

            if (kick != 0 && i < range.Count)
            {
                float reach = Reach(body, root, outfit, kick, matrix);
                if (reach < farthest)
                {
                    farthest = reach;
                    hitIndex = i;
                }
            }
            var drawn = Draw(body, renderer, root, matrix, sequence, labels);
            Push(sequence, drawn);
            if (live)
            {
                var shown = sequence.Frames[sequence.Frames.Count - 1];
                for (int s = 1; s < smooth; s++) sequence.Frames.Add(shown);
                Give(sequence, ready, false);
            }
        }
        if (hitIndex >= 0 && range.Count > 1) sequence.HitShare = (hitIndex + 0.5f) / range.Count;

        if (step > 1)
        {
            var last = sequence.Frames[sequence.Frames.Count - 1];
            if (loops && count > 1)
            {
                previous.Clear();
                Snapshot(root, previous);
                for (int s = 1; s < smooth; s++)
                {
                    Blend(root, previous, first, (double)s / smooth, restore);
                    Push(sequence, Draw(body, renderer, root, matrix, sequence, labels));
                    Restore(restore);
                }
            }
            else
            {
                for (int s = 1; s < smooth; s++) sequence.Frames.Add(last);
            }
        }
        if (live && sequence.Packer == null)
        {
            foreach (var picture in sequence.Frames) Raw(picture);
        }
        Give(sequence, ready, true);
        return sequence;
    }

    public static DollPicture RenderStage(SwfMovie movie, float mirror, Func<int, int, float> pick = null)
    {
        var root = movie.CreateRoot();
        root.GotoAndStop(0);
        var bounds = SwfBounds.Measure(movie, root, SwfMatrix.Identity);
        if (bounds.IsEmpty || bounds.Width < 1 || bounds.Height < 1) return new DollPicture { Error = "nothing to draw in clip" };

        int left = (int)Math.Round(bounds.Left);
        int top = (int)Math.Round(bounds.Top);
        int width = Math.Max(1, (int)Math.Round(bounds.Right) - left);
        int body = Math.Max(1, (int)Math.Round(bounds.Bottom) - top);
        int extra = Math.Min(body, Math.Max(0, (int)Math.Round(body * mirror)));
        float scale = pick != null ? Math.Max(1f, pick(width, body + extra)) : 1f;
        int flat = width;
        width = Math.Max(1, (int)Math.Round(flat * scale));
        body = Math.Max(1, (int)Math.Round(body * scale));
        extra = Math.Min(body, (int)Math.Round(extra * scale));
        int height = body + extra;
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        var picture = new DollPicture { Width = width, Height = height, FrameRate = StageRate, Scale = scale };

        using (var surface = SKSurface.Create(info))
        {
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.Black);
            canvas.Translate(0, height);
            canvas.Scale(1, -1);
            canvas.Scale(scale, scale);
            canvas.Translate(-left, -top);
            using (var renderer = new SwfRenderer(movie)) renderer.Draw(canvas, root, SwfMatrix.Identity);
            canvas.Flush();
            using var pixmap = surface.PeekPixels();
            picture.Rgba = new byte[info.BytesSize];
            Marshal.Copy(pixmap.GetPixels(), picture.Rgba, 0, picture.Rgba.Length);
        }

        int stride = width * 4;
        for (int row = 0; row < extra; row++)
            Buffer.BlockCopy(picture.Rgba, (2 * extra - 1 - row) * stride, picture.Rgba, row * stride, stride);
        picture.PivotX = -left * scale / width;
        picture.PivotY = (height + top * scale) / height;
        Content(picture);
        return picture;
    }

    private static void Content(DollPicture picture)
    {
        int width = picture.Width, height = picture.Height;
        var rgba = picture.Rgba;
        int x0 = width, x1 = -1, y0 = height, y1 = -1;
        for (int y = 0; y < height; y++)
        {
            int row = y * width * 4;
            int first = -1, last = -1;
            for (int x = 0; x < width; x++)
            {
                int at = row + x * 4;
                if (rgba[at] + rgba[at + 1] + rgba[at + 2] <= 12) continue;
                if (first < 0) first = x;
                last = x;
            }
            if (first < 0) continue;
            if (first < x0) x0 = first;
            if (last > x1) x1 = last;
            if (y < y0) y0 = y;
            y1 = y;
        }
        if (x1 < x0 || y1 < y0) return;
        picture.ContentLeft = x0 / (float)width;
        picture.ContentRight = (x1 + 1) / (float)width;
        picture.ContentBottom = y0 / (float)height;
        picture.ContentTop = (y1 + 1) / (float)height;
    }

    public static DollSequence RenderClip(SwfMovie movie, string symbol, float scale, int smooth, bool sharp = true)
    {
        var root = movie.CreateInstance(symbol);
        if (root == null) return new DollSequence { Label = symbol, FrameRate = StageRate, Error = $"clip has no symbol {symbol}" };
        root.GotoFrame(0);
        root.Play();
        return RenderClipInstance(movie, root, symbol, scale, smooth, sharp);
    }

    public static DollSequence RenderClipInstance(SwfMovie movie, MovieClip root, string symbol, float scale, int smooth, bool sharp = true)
    {
        var sequence = new DollSequence { Label = symbol, FrameRate = StageRate };
        var matrix = new SwfMatrix(scale, 0, 0, scale, 0, 0);
        smooth = Math.Clamp(smooth, 1, 4);
        sequence.FrameRate *= smooth;
        var labels = new Dictionary<string, LabelRange> { [symbol] = new LabelRange(0, root.FrameCount) };
        sequence.Labels = labels;
        var previous = new Dictionary<DisplayObject, Pose>();
        var current = new Dictionary<DisplayObject, Pose>();
        var restore = new List<(DisplayObject Layer, Pose Saved)>();

        using var renderer = new SwfRenderer(movie);
        for (int i = 0; i < root.FrameCount; i++)
        {
            if (i > 0)
            {
                previous.Clear();
                Snapshot(root, previous);
                root.Advance();
                if (smooth > 1)
                {
                    current.Clear();
                    Snapshot(root, current);
                    for (int s = 1; s < smooth; s++)
                    {
                        Blend(root, previous, current, (double)s / smooth, restore);
                        Push(sequence, Finish(Rasterize(movie, renderer, root, matrix, false, sharp), sequence, labels));
                        Restore(restore);
                    }
                }
            }
            Push(sequence, Finish(Rasterize(movie, renderer, root, matrix, false, sharp), sequence, labels));
        }
        if (smooth > 1)
        {
            var last = sequence.Frames[sequence.Frames.Count - 1];
            for (int s = 1; s < smooth; s++) sequence.Frames.Add(last);
        }
        if (sequence.Frames.Count > 0) sequence.BodyHeight = sequence.Frames[0].Height;
        return sequence;
    }

    private static DollPicture Finish(DollPicture picture, DollSequence sequence, Dictionary<string, LabelRange> labels)
    {
        picture.BodyHeight = sequence.BodyHeight;
        picture.FrameRate = sequence.FrameRate;
        picture.Labels = labels;
        return picture;
    }
}
