using NewAge.Swf.Display;
using NewAge.Swf.Shapes;
using SkiaSharp;

namespace NewAge.Swf.Skia;

public static class SwfBounds
{
    public static SKRect Measure(SwfMovie movie, MovieClip clip, in SwfMatrix matrix)
    {
        var rect = SKRect.Empty;
        bool any = false;
        Walk(movie, clip, matrix, ref rect, ref any);
        return any ? rect : SKRect.Empty;
    }

    private const double Faint = 12.0 / 255.0;

    public static SKRect MeasureVisible(MovieClip clip, in SwfMatrix matrix)
    {
        var rect = SKRect.Empty;
        bool any = false;
        See(clip, matrix, SwfColorTransform.Identity, ref rect, ref any);
        return any ? rect : SKRect.Empty;
    }

    private static void See(MovieClip clip, in SwfMatrix matrix, in SwfColorTransform color, ref SKRect rect, ref bool any)
    {
        var layers = clip.Layers;
        for (int i = 0; i < layers.Count; i++)
        {
            var layer = layers[i];
            if (!layer.Visible) continue;
            if (!layer.IsMask)
            {
                SeeLayer(clip.Movie, layer, matrix, color, ref rect, ref any);
                continue;
            }
            int last = i;
            while (last + 1 < layers.Count && layers[last + 1].Depth <= layer.ClipDepth) last++;
            var window = SKRect.Empty;
            bool open = false;
            Layer(clip.Movie, layer, matrix, ref window, ref open);
            for (int j = i + 1; open && j <= last; j++)
            {
                var inner = SKRect.Empty;
                bool found = false;
                SeeLayer(clip.Movie, layers[j], matrix, color, ref inner, ref found);
                if (found && inner.IntersectsWith(window)) Include(ref rect, ref any, SKRect.Intersect(inner, window));
            }
            i = last;
        }
    }

    private static void SeeLayer(SwfMovie owner, DisplayObject layer, in SwfMatrix matrix, in SwfColorTransform parentColor, ref SKRect rect, ref bool any)
    {
        var color = layer.ColorTransform.Concat(parentColor);
        if (!Seen(1, color)) return;
        var inner = SKRect.Empty;
        bool found = false;
        if (layer.Clip is not null) See(layer.Clip, layer.Matrix.Concat(matrix), color, ref inner, ref found);
        else if (ShapeOf(owner, layer) is { } shape)
        {
            var place = SwfRenderer.ToSkia(layer.Matrix.Concat(matrix));
            foreach (var path in shape.Paths)
                if (Seen(path, color)) Trace(path, place, ref inner, ref found);
        }
        if (!found) return;
        float pad = Pad(layer.Filters, matrix);
        inner.Inflate(pad, pad);
        Include(ref rect, ref any, inner);
    }

    private static bool Seen(double alpha, in SwfColorTransform color) => alpha * color.AMul + color.AAdd / 255.0 > Faint;

    private static bool Seen(SwfPath path, in SwfColorTransform color) =>
        Seen(path.Fill, color) || (path.Stroke is { } stroke && (stroke.Fill is not null ? Seen(stroke.Fill, color) : Seen(stroke.Color.A / 255.0, color)));

    private static bool Seen(SwfFillStyle fill, in SwfColorTransform color)
    {
        switch (fill)
        {
            case null: return false;
            case SwfSolidFill solid: return Seen(solid.Color.A / 255.0, color);
            case SwfGradientFill gradient:
                foreach (var stop in gradient.Stops)
                    if (Seen(stop.Color.A / 255.0, color)) return true;
                return false;
            default: return true;
        }
    }

    private static SwfShape ShapeOf(SwfMovie owner, DisplayObject layer) => owner.KindOf(layer.CharacterId) switch
    {
        SwfCharacterKind.Shape => owner.GetShape(layer.CharacterId),
        SwfCharacterKind.MorphShape => owner.GetMorphShape(layer.CharacterId, layer.Ratio),
        _ => null,
    };

    private static void Trace(SwfPath path, in SKMatrix place, ref SKRect rect, ref bool any)
    {
        foreach (var command in path.Commands)
        {
            Include(ref rect, ref any, place.MapPoint((float)command.X, (float)command.Y));
            if (command.Verb == SwfPathVerb.QuadTo)
                Include(ref rect, ref any, place.MapPoint((float)command.ControlX, (float)command.ControlY));
        }
    }

    private static void Include(ref SKRect rect, ref bool any, in SKRect more)
    {
        Include(ref rect, ref any, new SKPoint(more.Left, more.Top));
        Include(ref rect, ref any, new SKPoint(more.Right, more.Bottom));
    }

    private static void Walk(SwfMovie movie, MovieClip clip, in SwfMatrix matrix, ref SKRect rect, ref bool any)
    {
        var owner = clip.Movie;
        foreach (var layer in clip.Layers)
        {
            if (!layer.Visible) continue;
            float pad = Pad(layer.Filters, matrix);
            if (pad <= 0f)
            {
                Layer(owner, layer, matrix, ref rect, ref any);
                continue;
            }
            var inner = SKRect.Empty;
            bool found = false;
            Layer(owner, layer, matrix, ref inner, ref found);
            if (!found) continue;
            Include(ref rect, ref any, new SKPoint(inner.Left - pad, inner.Top - pad));
            Include(ref rect, ref any, new SKPoint(inner.Right + pad, inner.Bottom + pad));
        }
    }

    private static void Layer(SwfMovie owner, DisplayObject layer, in SwfMatrix matrix, ref SKRect rect, ref bool any)
    {
        var m = layer.Matrix.Concat(matrix);

        if (layer.Clip is not null)
        {
            Walk(owner, layer.Clip, m, ref rect, ref any);
            return;
        }

        var shape = owner.KindOf(layer.CharacterId) switch
        {
            SwfCharacterKind.Shape => owner.GetShape(layer.CharacterId),
            SwfCharacterKind.MorphShape => owner.GetMorphShape(layer.CharacterId, layer.Ratio),
            _ => null,
        };
        if (shape is null) return;

        var skMatrix = SwfRenderer.ToSkia(m);
        foreach (var path in shape.Paths)
        {
            foreach (var command in path.Commands)
            {
                var p = skMatrix.MapPoint((float)command.X, (float)command.Y);
                Include(ref rect, ref any, p);
                if (command.Verb == Swf.Shapes.SwfPathVerb.QuadTo)
                    Include(ref rect, ref any, skMatrix.MapPoint((float)command.ControlX, (float)command.ControlY));
            }
        }
    }

    private static float Pad(IReadOnlyList<SwfFilter> filters, in SwfMatrix matrix)
    {
        if (filters is null || filters.Count == 0) return 0f;
        double scale = Math.Sqrt(Math.Abs(matrix.A * matrix.D - matrix.B * matrix.C));
        double pad = 0;
        foreach (var filter in filters)
        {
            if (filter.Inner || filter.Kind is not (SwfFilterKind.Blur or SwfFilterKind.Glow or SwfFilterKind.DropShadow)) continue;
            double blur = Math.Max(filter.BlurX, filter.BlurY);
            int passes = Math.Max(1, filter.Passes);
            pad += Math.Max(blur * passes * 0.5, 3.0 * blur * Math.Sqrt(passes / 12.0));
            if (filter.Kind == SwfFilterKind.DropShadow) pad += filter.Distance;
        }
        return (float)(pad * scale);
    }

    private static void Include(ref SKRect rect, ref bool any, SKPoint p)
    {
        if (!any)
        {
            rect = new SKRect(p.X, p.Y, p.X, p.Y);
            any = true;
            return;
        }
        if (p.X < rect.Left) rect.Left = p.X;
        if (p.X > rect.Right) rect.Right = p.X;
        if (p.Y < rect.Top) rect.Top = p.Y;
        if (p.Y > rect.Bottom) rect.Bottom = p.Y;
    }
}
