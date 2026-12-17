using System;
using System.Collections.Generic;
using System.Linq;

namespace PolyKerf.Tests.Data;

/// <summary>Unions with many edges that coincide and run in opposite directions: the Minkowski difference of two concave
/// polygons, as the union of the differences of their convex parts.</summary>
internal static class PartPair
{
    public const int Kinds = 6;

    /// <summary>Makes a union from its number. The kinds take turns, and all but two of them have four decimals.</summary>
    public static ClipInput Create(long number)
    {
        var random = new Random((int)number);
        int kind = (int)(number % Kinds);
        long scale = kind == 4 ? 1 : 10_000;
        Path64 a = Polygon(random, kind), b = random.Next(3) switch
        {
            0 when kind != 5 => Rotated(a, random.Next(4)), // a copy of the same shape is the most common neighbour
            _ => Polygon(random, kind == 5 ? 2 + random.Next(2) : kind),
        };

        // only a smaller polygon fits into the other, or into its pocket, and leaves a hole
        if (kind == 5 || random.Next(2) == 0) a = Scaled(a, 2 + random.Next(4));
        if (random.Next(2) == 0) (a, b) = (b, a);

        a = Scaled(a, kind == 1 ? 1 : scale);
        b = Scaled(b, kind == 1 ? 1 : scale);

        // either what the pairs of parts cover, or what the outlines do, as Minkowski.Diff has it
        return new ClipInput(ClipType.Union, FillRule.NonZero,
            random.Next(4) == 0 ? Outlines(a, b) : Pairs(a, b, random.Next(2) == 0), [], []);
    }

    private static List<(long X, long Y)[]> Pairs(Path64 a, Path64 b, bool merge)
    {
        List<Path64> partsA = ConvexParts.Triangles(a), partsB = ConvexParts.Triangles(b);

        if (merge) (partsA, partsB) = (ConvexParts.Merge(partsA), ConvexParts.Merge(partsB));

        return partsA.SelectMany(p => partsB.Select(q => ConvexParts.Difference(p, q))).ToList();
    }

    private static List<(long X, long Y)[]> Outlines(Path64 a, Path64 b)
    {
        static IEnumerable<Path64> Edges(Path64 path) => path.Select((pt, i) => new Path64 { pt, path[(i + 1) % path.Count] });

        return Edges(a).SelectMany(p => Edges(b).Select(q => ConvexParts.Difference(p, q))).Where(p => p.Length > 2).ToList();
    }

    private static Path64 Polygon(Random random, int kind) => kind switch
    {
        0 or 4 => Star(random, 5 + random.Next(6), 25),
        1 => Star(random, 5 + random.Next(6), 1_000_000 + random.Next(2_000_000)),
        2 => Steps(random, false),
        3 => Steps(random, true),
        _ => Pocket(random),
    };

    // a block with a pocket that is wider inside than at its mouth
    private static Path64 Pocket(Random random)
    {
        long left = 1 + random.Next(4), inner = 4 + random.Next(8), right = left + inner, width = right + 1 + random.Next(4);
        long mouthLeft = left + 1 + random.Next(2), mouthRight = Math.Max(mouthLeft + 1, right - random.Next(3));
        long bottom = 1 + random.Next(4), lip = bottom + 3 + random.Next(8), top = lip + 1 + random.Next(3);

        Path64 path =
        [
            new(0, 0), new(width, 0), new(width, top), new(mouthRight, top), new(mouthRight, lip), new(right, lip),
            new(right, bottom + random.Next(2)), new(left, bottom), new(left, lip), new(mouthLeft, lip), new(mouthLeft, top),
            new(0, top),
        ];
        RemoveFlatCorners(path);
        return path;
    }

    // a point in each of a number of directions, so that it can't cross itself
    private static Path64 Star(Random random, int points, int radius)
    {
        while (true)
        {
            var path = new Path64();

            for (int i = 0; i < points; i++)
            {
                (double sin, double cos) = Math.SinCos(2 * Math.PI * (i + 0.8 * random.NextDouble()) / points);
                double distance = radius * (0.2 + 0.8 * random.NextDouble());
                path.Add(new Point64(distance * cos, distance * sin));
            }

            if (IsSimple(path)) return path;
        }
    }

    // columns of different heights side by side, above and below a common line, perhaps with corners cut off
    private static Path64 Steps(Random random, bool cutCorners)
    {
        while (true)
        {
            int columns = 2 + random.Next(4);
            long x = 0;
            List<Point64> below = [], above = [];

            for (int i = 0; i < columns; i++)
            {
                long width = 2 + random.Next(8), top = 2 + random.Next(12), bottom = -random.Next(3) * random.Next(6);
                bool cut = cutCorners && random.Next(3) == 0;
                below.AddRange([new(x, bottom), new(x + width, bottom)]);
                above.AddRange(cut ? [new(x, top - 1), new(x + 1, top), new(x + width, top)] : [new(x, top), new(x + width, top)]);
                x += width;
            }

            above.Reverse();
            Path64 path = new(below.Concat(above));
            RemoveFlatCorners(path);

            if (IsSimple(path)) return path;
        }
    }

    private static void RemoveFlatCorners(Path64 path)
    {
        Geometry.StripDuplicates(path, true);

        for (int i = path.Count - 1; i >= 0; i--)
        {
            Point64 previous = path[(i + path.Count - 1) % path.Count], next = path[(i + 1) % path.Count];

            if (Geometry.IsCollinear(previous, path[i], next)) path.RemoveAt(i);
        }
    }

    private static bool IsSimple(Path64 path)
    {
        int n = path.Count;

        if (n < 4 || Geometry.Area(path) <= 0) return false;

        for (int i = 0; i < n; i++)
        {
            Point64 a = path[i], b = path[(i + 1) % n];

            if (Geometry.IsCollinear(a, b, path[(i + 2) % n])) return false;

            for (int j = i + 1; j < n; j++)
            {
                if (j == i + 1 || (j + 1) % n == i) continue;
                if (Touch(a, b, path[j], path[(j + 1) % n])) return false;
            }
        }

        return true;
    }

    private static bool Touch(Point64 a, Point64 b, Point64 c, Point64 d)
    {
        int c1 = Geometry.CrossProductSign(a, b, c), d1 = Geometry.CrossProductSign(a, b, d);
        int a1 = Geometry.CrossProductSign(c, d, a), b1 = Geometry.CrossProductSign(c, d, b);
        return c1 * d1 <= 0 && a1 * b1 <= 0 && Math.Max(Math.Min(a.X, b.X), Math.Min(c.X, d.X)) <= Math.Min(Math.Max(a.X, b.X), Math.Max(c.X, d.X)) &&
            Math.Max(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y)) <= Math.Min(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y));
    }

    private static Path64 Rotated(Path64 path, int quarters) => new(path.Select(pt => quarters switch
    {
        0 => pt,
        1 => new Point64(-pt.Y, pt.X),
        2 => new Point64(-pt.X, -pt.Y),
        _ => new Point64(pt.Y, -pt.X),
    }));

    private static Path64 Scaled(Path64 path, long scale) => new(path.Select(pt => new Point64(pt.X * scale, pt.Y * scale)));
}
