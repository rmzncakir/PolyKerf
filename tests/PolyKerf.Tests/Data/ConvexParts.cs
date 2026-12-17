using System;
using System.Collections.Generic;
using System.Linq;

namespace PolyKerf.Tests.Data;

/// <summary>Splits polygons into convex parts and subtracts convex polygons, with exact integer arithmetic.</summary>
internal static class ConvexParts
{
    /// <summary>Cuts a simple polygon, wound counter-clockwise, into triangles.</summary>
    public static List<Path64> Triangles(Path64 polygon)
    {
        var rest = polygon.ToList();
        var parts = new List<Path64>();

        while (rest.Count > 2)
        {
            bool found = false;

            for (int i = 0; i < rest.Count && !found; i++)
            {
                Point64 a = rest[(i + rest.Count - 1) % rest.Count], b = rest[i], c = rest[(i + 1) % rest.Count];
                int turn = Geometry.CrossProductSign(a, b, c);

                if (turn < 0) continue;

                if (turn > 0)
                {
                    if (rest.Exists(pt => pt != a && pt != b && pt != c && IsInTriangle(pt, a, b, c))) continue;

                    parts.Add([a, b, c]);
                }

                rest.RemoveAt(i);
                found = true;
            }

            if (!found) throw new ArgumentException("The polygon isn't simple.", nameof(polygon));
        }

        return parts;
    }

    /// <summary>Joins parts that share an edge, for as long as the result stays convex.</summary>
    public static List<Path64> Merge(List<Path64> parts)
    {
        var result = new List<Path64>(parts);

        for (int i = 0; i < result.Count; i++)
        {
            for (int j = i + 1; j < result.Count; j++)
            {
                if (TryJoin(result[i], result[j]) is not { } joined) continue;

                result[i] = joined;
                result.RemoveAt(j);
                j = i; // the larger part may now fit others that it didn't before
            }
        }

        return result;
    }

    /// <summary>Returns every difference of a point of one convex polygon and a point of another.</summary>
    public static (long X, long Y)[] Difference(Path64 a, Path64 b) =>
        Hull(a.SelectMany(p => b.Select(q => new Point64(p.X - q.X, p.Y - q.Y))));

    /// <summary>The convex hull, wound counter-clockwise and without points that lie on its edges.</summary>
    public static (long X, long Y)[] Hull(IEnumerable<Point64> points)
    {
        Point64[] sorted = points.Distinct().OrderBy(pt => (pt.X, pt.Y)).ToArray();

        static List<Point64> Half(IEnumerable<Point64> points)
        {
            var half = new List<Point64>();

            foreach (Point64 pt in points)
            {
                while (half.Count > 1 && Geometry.CrossProductSign(half[^2], half[^1], pt) <= 0) half.RemoveAt(half.Count - 1);

                half.Add(pt);
            }

            return half;
        }

        return Half(sorted).SkipLast(1).Concat(Half(sorted.Reverse()).SkipLast(1)).Select(pt => (pt.X, pt.Y)).ToArray();
    }

    private static bool IsInTriangle(Point64 pt, Point64 a, Point64 b, Point64 c) =>
        Geometry.CrossProductSign(a, b, pt) >= 0 && Geometry.CrossProductSign(b, c, pt) >= 0 &&
        Geometry.CrossProductSign(c, a, pt) >= 0;

    private static Path64? TryJoin(Path64 a, Path64 b)
    {
        for (int i = 0; i < a.Count; i++)
        {
            Point64 from = a[i], to = a[(i + 1) % a.Count];
            int k = b.IndexOf(to);

            if (k < 0 || b[(k + 1) % b.Count] != from) continue;

            // a from the shared edge's end all the way around to its start, then the rest of b
            var joined = new Path64();

            for (int n = 1; n <= a.Count; n++) joined.Add(a[(i + n) % a.Count]);
            for (int n = 2; n < b.Count; n++) joined.Add(b[(k + n) % b.Count]);

            bool isConvex = Enumerable.Range(0, joined.Count).All(n => Geometry.CrossProductSign(
                joined[n], joined[(n + 1) % joined.Count], joined[(n + 2) % joined.Count]) >= 0);
            return isConvex ? joined : null;
        }

        return null;
    }
}
