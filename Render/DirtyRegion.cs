namespace UVCMirror;

/// <summary>
/// An integer pixel rectangle, right/bottom exclusive. Used for the areas of a frame that
/// changed: in source pixels on the capture side, in output pixels on the render side.
/// Kept as the app's own type so neither side depends on a binding's rectangle struct.
/// </summary>
public readonly record struct PixelRect(int L, int T, int R, int B)
{
    public int W => R - L;
    public int H => B - T;
    public bool IsEmpty => R <= L || B <= T;
    public long Area => IsEmpty ? 0 : (long)W * H;

    public PixelRect Union(PixelRect o)
        => IsEmpty ? o : o.IsEmpty ? this
         : new(Math.Min(L, o.L), Math.Min(T, o.T), Math.Max(R, o.R), Math.Max(B, o.B));

    public PixelRect Intersect(PixelRect o)
        => new(Math.Max(L, o.L), Math.Max(T, o.T), Math.Min(R, o.R), Math.Min(B, o.B));

    public PixelRect Inflate(int d) => new(L - d, T - d, R + d, B + d);

    /// <summary>Overlapping or sharing an edge.</summary>
    public bool Touches(PixelRect o) => L <= o.R && o.L <= R && T <= o.B && o.T <= B;
}

public static class DirtyRects
{
    /// <summary>
    /// Merge a list of rectangles into fewer, larger ones. Every pixel of the input stays
    /// covered - merging only ever grows the area - so the result is always safe to redraw;
    /// the merging just trades a few extra pixels for fewer draw calls.
    /// </summary>
    public static void Coalesce(List<PixelRect> rects, int maxCount = 16)
    {
        rects.RemoveAll(r => r.IsEmpty);
        if (rects.Count <= 1) return;

        // A few hundred tiny rectangles (scrolling text, a busy desktop) are not worth
        // pairing up one by one: one bounding box is cheaper to work out and to draw.
        if (rects.Count > 128)
        {
            var all = rects[0];
            for (int i = 1; i < rects.Count; i++) all = all.Union(rects[i]);
            rects.Clear();
            rects.Add(all);
            return;
        }

        // Join anything that overlaps or touches, or whose union wastes little.
        bool merged = true;
        while (merged)
        {
            merged = false;
            for (int i = 0; i < rects.Count && !merged; i++)
                for (int j = i + 1; j < rects.Count; j++)
                {
                    var a = rects[i]; var b = rects[j];
                    var u = a.Union(b);
                    if (a.Touches(b) || u.Area * 4 <= (a.Area + b.Area) * 5)
                    {
                        rects[i] = u;
                        rects.RemoveAt(j);
                        merged = true;
                        break;
                    }
                }
        }

        // Still too many: merge the pair that costs the fewest extra pixels.
        while (rects.Count > maxCount)
        {
            int bi = 0, bj = 1; long best = long.MaxValue;
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                {
                    long waste = rects[i].Union(rects[j]).Area - rects[i].Area - rects[j].Area;
                    if (waste < best) { best = waste; bi = i; bj = j; }
                }
            rects[bi] = rects[bi].Union(rects[bj]);
            rects.RemoveAt(bj);
        }
    }

    public static long TotalArea(List<PixelRect> rects)
    {
        long a = 0;
        foreach (var r in rects) a += r.Area;
        return a;
    }
}
