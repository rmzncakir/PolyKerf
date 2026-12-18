using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PolyKerf;

/// <summary>Shows with integers that triangles cover polygons, or that the polygons aren't what
/// <see cref="Clipper.Triangulate(Paths64, out Paths64, bool)"/> takes. It never reads the mesh the triangles were made
/// with, and checks whatever the triangulation tells it, so a mistake there can't get past it.</summary>
/// <remarks>The proof that a check that passes is right is in docs/triangulation.md.</remarks>
internal static class CoverCheck
{
    /// <summary>Whether every point that isn't on an edge is in as many triangles as the polygons wind around it, counted
    /// in the direction of their area.</summary>
    /// <remarks>It is if every triangle turns left and their outlines add up to the polygons' outline, counted in that
    /// direction. Each side of a triangle counts once, and each edge of the polygons once the other way. A side and an edge,
    /// or two sides, that run along each other in opposite directions cancel. What's left must pass along each piece of
    /// each line as often one way as the other.</remarks>
    /// <param name="polygons">The polygons.</param>
    /// <param name="triangles">The triangles.</param>
    /// <param name="pairs">For each side of a triangle, in order, and then each edge of the polygons, from the point before
    /// each point, the index of one that cancels it, or -1. Every pair is checked, so a wrong one makes the check fail.
    /// Without them, everything is counted, which takes longer.</param>
    public static bool Covers(Paths64 polygons, Paths64 triangles, int[]? pairs = null)
    {
        int sides = 3 * triangles.Count, count = sides, i = 0;

        foreach (Path64 path in polygons) count += path.Count;

        if (pairs is not null && pairs.Length != count) return false;

        int inside = GetInside(polygons);
        Dictionary<(Point64 From, Point64 To), int>? counts = null;

        foreach (Path64 path in triangles)
        {
            ReadOnlySpan<Point64> triangle = CollectionsMarshal.AsSpan(path);

            if (triangle.Length != 3 || CrossProduct(triangle[0], triangle[1], triangle[2]) <= 0) return false;

            for (int k = 0; k < 3; k++, i++)
            {
                if (!Count(i, triangle[k], triangle[k == 2 ? 0 : k + 1], 1)) return false;
            }
        }

        foreach (Path64 path in polygons)
        {
            ReadOnlySpan<Point64> points = CollectionsMarshal.AsSpan(path);

            for (int k = 0, previous = points.Length - 1; k < points.Length; previous = k++, i++)
            {
                if (!Count(i, points[previous], points[k], -inside)) return false;
            }
        }

        if (counts is null) return true;

        // Where a point lies on an edge, the two parts of the edge on its sides cancel the whole edge, along their line.
        var ends = new List<End>();

        foreach (KeyValuePair<(Point64 From, Point64 To), int> pair in counts)
        {
            if (pair.Value != 0) AddEnds(ends, pair.Key.From, pair.Key.To, pair.Value);
        }

        return AddsUpToNothing(ends);

        // Counts a side or an edge, unless it has a pair. The pair has to point back, and is compared when the second of
        // the two comes.
        bool Count(int i, Point64 from, Point64 to, int times)
        {
            int j = pairs is null ? -1 : pairs[i];

            if (j < 0)
            {
                if (from != to) Add(from, to, times);

                return true;
            }

            if (j >= pairs!.Length || j == i || pairs[j] != i) return false;
            if (j > i) return true;

            (Point64 otherFrom, Point64 otherTo, int otherTimes) = GetSegment(j);

            return (otherFrom == from && otherTo == to && otherTimes == -times) ||
                (otherFrom == to && otherTo == from && otherTimes == times);
        }

        (Point64 From, Point64 To, int Times) GetSegment(int i)
        {
            if (i < sides)
            {
                ReadOnlySpan<Point64> triangle = CollectionsMarshal.AsSpan(triangles[i / 3]);
                int k = i % 3;
                return (triangle[k], triangle[k == 2 ? 0 : k + 1], 1);
            }

            int p = 0;

            for (i -= sides; i >= polygons[p].Count; p++) i -= polygons[p].Count;

            Path64 path = polygons[p];
            return (path[i == 0 ? path.Count - 1 : i - 1], path[i], -inside);
        }

        // A segment from right to left, or downward, is counted the other way round.
        void Add(Point64 from, Point64 to, int times)
        {
            bool isForward = from.X != to.X ? from.X < to.X : from.Y < to.Y;

            counts ??= [];
            ref int value = ref CollectionsMarshal.GetValueRefOrAddDefault(counts, isForward ? (from, to) : (to, from), out _);
            value += isForward ? times : -times;
        }
    }

    /// <summary>Whether two segments are edges of the polygons and cross, each through the inside of the other.</summary>
    public static bool Cross(Paths64 polygons, Point64 a, Point64 b, Point64 c, Point64 d) =>
        Int128.Sign(CrossProduct(a, b, c)) * Int128.Sign(CrossProduct(a, b, d)) < 0 &&
        Int128.Sign(CrossProduct(c, d, a)) * Int128.Sign(CrossProduct(c, d, b)) < 0 &&
        IsEdge(polygons, a, b) && IsEdge(polygons, c, d);

    /// <summary>Whether the polygons wind around the middle of a triangle a number of times other than none or once in the
    /// direction of their area. Paths whose points all lie on one line are left out, as they wind around no point. A middle
    /// on an edge of another path proves nothing.</summary>
    public static bool WindsWrong(Paths64 polygons, Point64 a, Point64 b, Point64 c)
    {
        // three times the middle, so that it has whole coordinates
        Int128 x = (Int128)a.X + b.X + c.X, y = (Int128)a.Y + b.Y + c.Y;
        int winding = 0;

        foreach (Path64 path in polygons)
        {
            if (IsFlat(path)) continue;

            for (int i = 0, previous = path.Count - 1; i < path.Count; previous = i++)
            {
                Point64 p = path[previous], q = path[i];

                if (p == q) continue;

                Int128 px = 3 * (Int128)p.X, py = 3 * (Int128)p.Y, qx = 3 * (Int128)q.X, qy = 3 * (Int128)q.Y;

                // left of the edge if positive, a third of the cross product with everything three times as large
                Int128 side = ((Int128)(q.X - p.X) * (y - py)) - ((Int128)(q.Y - p.Y) * (x - px));

                if (side == 0 && x >= Int128.Min(px, qx) && x <= Int128.Max(px, qx) && y >= Int128.Min(py, qy) &&
                    y <= Int128.Max(py, qy))
                {
                    return false;
                }

                // edges that pass the middle on its right, counted up if they go up and down if they go down
                if (py <= y && qy > y && side > 0) winding++;
                else if (py > y && qy <= y && side < 0) winding--;
            }
        }

        return winding != 0 && winding != GetInside(polygons);
    }

    private static bool IsFlat(Path64 path)
    {
        ReadOnlySpan<Point64> points = CollectionsMarshal.AsSpan(path);
        int second = points.IndexOfAnyExcept(points.IsEmpty ? default : points[0]);

        if (second < 0) return true;

        foreach (Point64 point in points[(second + 1)..])
        {
            if (CrossProduct(points[0], points[second], point) != 0) return false;
        }

        return true;
    }

    // 1 if the polygons' area is positive, which is where they turn left, or else -1
    private static int GetInside(Paths64 polygons)
    {
        Int128 area = 0;

        // Only the sum needs to fit, since additions wrap around. A valid input's does, being at most 2^125.
        foreach (Path64 path in polygons)
        {
            for (int i = 2; i < path.Count; i++) area += CrossProduct(path[0], path[i - 1], path[i]);
        }

        return area < 0 ? -1 : 1;
    }

    /// <summary>Where a segment that goes right, or up, starts and ends on its line.</summary>
    /// <param name="Dx">The direction, as small as whole numbers allow, so that it's the same for all on the line.</param>
    /// <param name="Dy">The direction's other part.</param>
    /// <param name="Offset">Which of the lines in that direction it is.</param>
    /// <param name="At">How far along the line: x, or y on an upright one.</param>
    /// <param name="Count">How many times the segment starts here, less how many times it ends here.</param>
    private readonly record struct End(long Dx, long Dy, Int128 Offset, long At, int Count) : IComparable<End>
    {
        public int CompareTo(End other) =>
            Dx != other.Dx ? Dx.CompareTo(other.Dx) :
            Dy != other.Dy ? Dy.CompareTo(other.Dy) :
            Offset != other.Offset ? Offset.CompareTo(other.Offset) :
            At.CompareTo(other.At);
    }

    // from comes before to, by x and then by y
    private static void AddEnds(List<End> ends, Point64 from, Point64 to, int count)
    {
        long dx = to.X - from.X, dy = to.Y - from.Y;
        long divisor = (long)Gcd((ulong)Math.Abs(dx), (ulong)Math.Abs(dy));

        (dx, dy) = (dx / divisor, dy / divisor);
        Int128 offset = Multiply(dx, from.Y) - Multiply(dy, from.X);

        ends.Add(new End(dx, dy, offset, dx != 0 ? from.X : from.Y, count));
        ends.Add(new End(dx, dy, offset, dx != 0 ? to.X : to.Y, -count));

        static ulong Gcd(ulong a, ulong b)
        {
            while (b != 0) (a, b) = (b, a % b);

            return a;
        }
    }

    // whether the ends at each point of each line add up to nothing
    private static bool AddsUpToNothing(List<End> ends)
    {
        ends.Sort();

        for (int i = 0; i < ends.Count;)
        {
            int sum = 0, first = i;

            for (; i < ends.Count && ends[i].CompareTo(ends[first]) == 0; i++) sum += ends[i].Count;

            if (sum != 0) return false;
        }

        return true;
    }

    private static bool IsEdge(Paths64 polygons, Point64 a, Point64 b)
    {
        foreach (Path64 path in polygons)
        {
            for (int i = 0, previous = path.Count - 1; i < path.Count; previous = i++)
            {
                if ((path[previous] == a && path[i] == b) || (path[previous] == b && path[i] == a)) return true;
            }
        }

        return false;
    }

    private static Int128 CrossProduct(Point64 a, Point64 b, Point64 c) =>
        Multiply(b.X - a.X, c.Y - a.Y) - Multiply(b.Y - a.Y, c.X - a.X);

    // exact, and faster than multiplying two Int128 values
    private static Int128 Multiply(long a, long b) => new((ulong)Math.BigMul(a, b, out long low), (ulong)low);
}
