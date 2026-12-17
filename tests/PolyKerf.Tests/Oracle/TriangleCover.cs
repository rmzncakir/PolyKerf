using System;
using System.Collections.Generic;
using System.Linq;

namespace PolyKerf.Tests.Oracle;

/// <summary>Proves that triangles cover polygons exactly once, with integer arithmetic only.</summary>
/// <remarks>Going around every triangle passes along each inner edge once in each direction. So what's left after these
/// cancel out has to be the polygons' outline, piece by piece. If it is, then a point is in as many triangles as the polygons
/// wind around it, which is one inside and none outside.</remarks>
internal static class TriangleCover
{
    /// <returns>What is wrong, or null if nothing is.</returns>
    public static string? FindError(Paths64 polygons, Paths64 triangles)
    {
        HashSet<Point64> points = [.. polygons.SelectMany(path => path)];
        Int128 expected = TwiceArea(polygons), area = 0;

        foreach (Path64 triangle in triangles)
        {
            if (triangle.Count != 3) return $"{triangle.Count} points in a triangle";
            if (!triangle.All(points.Contains)) return $"a point that isn't in the input, in {triangle}";
            if (TwiceArea(triangle) <= 0) return $"an empty or reversed triangle, {triangle}";

            area += TwiceArea(triangle);
        }

        if (area != Int128.Abs(expected)) return $"twice the area is {area} instead of {Int128.Abs(expected)}";

        // on every line, where edges begin and end along it
        var ends = new Dictionary<(long Dx, long Dy, Int128 Offset, long Position), int>();

        foreach (Path64 triangle in triangles) AddOutline(triangle, 1);
        foreach (Path64 path in polygons) AddOutline(path, expected > 0 ? -1 : 1);

        (long Dx, long Dy, Int128 Offset, long Position) wrong = ends.FirstOrDefault(end => end.Value != 0).Key;
        return wrong == default ? null : $"triangles overlap or leave a gap along {wrong.Dx},{wrong.Dy} at {wrong.Position}";

        void AddOutline(Path64 path, int sign)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Point64 from = path[i], to = path[(i + 1) % path.Count];

                if (from == to) continue;

                long dx = to.X - from.X, dy = to.Y - from.Y;
                long divisor = (long)System.Numerics.BigInteger.GreatestCommonDivisor(dx, dy);

                // the same for both directions
                if (dx < 0 || (dx == 0 && dy < 0)) divisor = -divisor;

                (dx, dy) = (dx / divisor, dy / divisor);
                Int128 offset = ((Int128)dx * from.Y) - ((Int128)dy * from.X);
                Add((dx, dy, offset, dx == 0 ? from.Y : from.X), sign);
                Add((dx, dy, offset, dx == 0 ? to.Y : to.X), -sign);
            }
        }

        void Add((long Dx, long Dy, Int128 Offset, long Position) end, int sign) =>
            ends[end] = ends.GetValueOrDefault(end) + sign;
    }

    /// <summary>Compares triangles with polygons whose edges may have been moved a little, at random points.</summary>
    /// <param name="distance">How far an edge may have moved. Points nearer to one only have to be in one triangle or
    /// none.</param>
    /// <param name="random">Chooses the points.</param>
    /// <param name="isEitherWay">Whether the polygons may wind the other way than their area says, as long as they do
    /// so everywhere. A repair can remove most of the area, and then the rest decides.</param>
    /// <returns>What is wrong, or null if nothing is.</returns>
    public static string? FindErrorBeyond(Paths64 polygons, Paths64 triangles, double distance, Random random,
        bool isEitherWay = false)
    {
        HashSet<Point64> points = [.. polygons.SelectMany(path => path)];

        if (triangles.Find(t => t.Count != 3 || !t.All(points.Contains) || TwiceArea(t) <= 0) is { } bad)
            return $"not a triangle between points of the input, {bad}";

        (Point64 A, Point64 B)[] edges = polygons.SelectMany(path => path.Select((pt, i) => (pt, path[(i + 1) % path.Count])))
            .Where(e => e.pt != e.Item2).ToArray();
        int inside = isEitherWay ? 0 : TwiceArea(polygons) < 0 ? -1 : 1;
        IEnumerable<Point64> middles = triangles.Select(t => new Point64((t[0].X / 3) + (t[1].X / 3) + (t[2].X / 3),
            (t[0].Y / 3) + (t[1].Y / 3) + (t[2].Y / 3)));

        // beside an edge, where a mistake is most likely
        IEnumerable<Point64> besides = edges.Select(e =>
        {
            // the differences are exact as longs, while far from the origin two ends can be the same double
            double at = random.NextDouble(), dx = e.B.X - e.A.X, dy = e.B.Y - e.A.Y, length = Math.Sqrt((dx * dx) + (dy * dy));
            double away = (distance + 1 + (random.NextDouble() * 4)) * (random.Next(2) == 0 ? -1 : 1);
            return new Point64(e.A.X + (long)Math.Round((at * dx) - (away * dy / length)),
                e.A.Y + (long)Math.Round((at * dy) + (away * dx / length)));
        });

        foreach (Point64 pt in middles.Concat(besides).ToArray())
        {
            // a point on an edge of a triangle says nothing
            if (triangles.Exists(t => Enumerable.Range(0, 3).Any(i => IsOn(pt, t[i], t[(i + 1) % 3])))) continue;

            int covered = triangles.Count(t => Enumerable.Range(0, 3).All(i =>
                Geometry.CrossProductSign(t[i], t[(i + 1) % 3], pt) > 0));

            if (covered > 1) return $"{covered} triangles overlap at {pt}";
            if (edges.Any(e => GetDistance(pt, e.A, e.B) <= distance)) continue;

            int winding = edges.Sum(e => (e.A.Y <= pt.Y) == (e.B.Y <= pt.Y) ? 0
                : e.A.Y <= pt.Y ? (Geometry.CrossProductSign(e.A, e.B, pt) > 0 ? 1 : 0)
                : Geometry.CrossProductSign(e.A, e.B, pt) < 0 ? -1 : 0);

            if (inside == 0 && Math.Abs(winding) == 1) inside = winding;

            if (covered != (winding == 0 ? 0 : 1) || (winding != 0 && winding != inside))
                return $"{covered} triangles at {pt}, where the polygons wind {winding} times";
        }

        return null;

        static bool IsOn(Point64 pt, Point64 a, Point64 b) => Geometry.IsCollinear(a, pt, b) &&
            pt.X >= Math.Min(a.X, b.X) && pt.X <= Math.Max(a.X, b.X) && pt.Y >= Math.Min(a.Y, b.Y) && pt.Y <= Math.Max(a.Y, b.Y);

        static double GetDistance(Point64 pt, Point64 a, Point64 b)
        {
            // the products are exact, since the distance is tiny compared to the coordinates
            Int128 dx = b.X - a.X, dy = b.Y - a.Y, px = pt.X - a.X, py = pt.Y - a.Y, along = (px * dx) + (py * dy);

            if (along <= 0) return Math.Sqrt(Geometry.DistanceSqr(pt, a));
            if (along >= (dx * dx) + (dy * dy)) return Math.Sqrt(Geometry.DistanceSqr(pt, b));

            return Math.Abs((double)((dx * py) - (dy * px))) / Math.Sqrt(Geometry.DistanceSqr(a, b));
        }
    }

    /// <summary>Whether edges cross, or touch other than at their ends or at an end and the inside of another.</summary>
    public static bool HasCrossing(Paths64 polygons)
    {
        (Point64 A, Point64 B)[] edges = polygons.SelectMany(path => path.Select((pt, i) => (pt, path[(i + 1) % path.Count])))
            .Where(e => e.pt != e.Item2).OrderBy(e => Math.Min(e.pt.X, e.Item2.X)).ToArray();

        for (int i = 0; i < edges.Length; i++)
        {
            (Point64 a, Point64 b) = edges[i];
            long right = Math.Max(a.X, b.X);

            for (int j = i + 1; j < edges.Length && Math.Min(edges[j].A.X, edges[j].B.X) <= right; j++)
            {
                (Point64 c, Point64 d) = edges[j];

                if (Geometry.CrossProductSign(a, b, c) * Geometry.CrossProductSign(a, b, d) < 0 &&
                    Geometry.CrossProductSign(c, d, a) * Geometry.CrossProductSign(c, d, b) < 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static Int128 TwiceArea(Paths64 paths) => paths.Aggregate(Int128.Zero, (sum, path) => sum + TwiceArea(path));

    private static Int128 TwiceArea(Path64 path)
    {
        Int128 sum = 0;

        for (int i = 0; i < path.Count; i++)
        {
            Point64 a = path[i], b = path[(i + 1) % path.Count];
            sum += ((Int128)a.X * b.Y) - ((Int128)b.X * a.Y);
        }

        return sum;
    }
}
