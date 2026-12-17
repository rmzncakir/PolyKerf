using System;
using System.Collections.Generic;
using C2 = Clipper2Lib;

namespace PolyKerf.Benchmarks;

/// <summary>The same input for both libraries, made the same way on every run.</summary>
internal static class Shapes
{
    /// <summary>A part with teeth: corners alternately on two circles, moved a little at random. Concave, so a Minkowski sum
    /// or difference has to unite many overlapping quadrilaterals.</summary>
    public static (long X, long Y)[] Gear(int points, long radius, int seed)
    {
        var random = new Random(seed);
        var result = new (long X, long Y)[points];

        for (int i = 0; i < points; i++)
        {
            double angle = 2 * Math.PI * i / points;
            double r = radius * ((i % 2 == 0 ? 1.0 : 0.6) + (0.1 * random.NextDouble()));
            result[i] = ((long)Math.Round(r * Math.Cos(angle)), (long)Math.Round(r * Math.Sin(angle)));
        }

        return result;
    }

    /// <summary>A part with teeth and four round holes, 264 points in all. The holes are wound the other way.</summary>
    public static List<(long X, long Y)[]> Part(long radius)
    {
        List<(long X, long Y)[]> part = [Gear(200, radius, 3)];

        for (int k = 0; k < 4; k++)
        {
            double angle = k * Math.PI / 2;
            (long X, long Y)[] hole = Circle(16, (long)(0.3 * radius * Math.Cos(angle)), (long)(0.3 * radius * Math.Sin(angle)),
                radius / 12);
            Array.Reverse(hole);
            part.Add(hole);
        }

        return part;
    }

    public static Paths64 ToPolyKerf(List<(long X, long Y)[]> paths)
    {
        var result = new Paths64(paths.Count);

        foreach ((long X, long Y)[] path in paths) result.Add(ToPolyKerf(path));

        return result;
    }

    public static C2.Paths64 ToClipper2(List<(long X, long Y)[]> paths)
    {
        var result = new C2.Paths64(paths.Count);

        foreach ((long X, long Y)[] path in paths) result.Add(ToClipper2(path));

        return result;
    }

    /// <summary>A circle with its corners in counter-clockwise order.</summary>
    public static (long X, long Y)[] Circle(int points, long x, long y, long radius)
    {
        var result = new (long X, long Y)[points];

        for (int i = 0; i < points; i++)
        {
            double angle = 2 * Math.PI * i / points;
            result[i] = (x + (long)Math.Round(radius * Math.Cos(angle)), y + (long)Math.Round(radius * Math.Sin(angle)));
        }

        return result;
    }

    public static Paths64 FromClipper2(C2.Paths64 paths)
    {
        var result = new Paths64(paths.Count);

        foreach (C2.Path64 path in paths)
        {
            var copy = new Path64(path.Count);

            foreach (C2.Point64 pt in path) copy.Add(new Point64(pt.X, pt.Y));

            result.Add(copy);
        }

        return result;
    }

    /// <summary>Throws unless the two results cover the same region, apart from a strip a unit wide along the edges, where
    /// the libraries may round crossings differently.</summary>
    public static void CheckSame(Paths64 ours, C2.Paths64 theirs)
    {
        double differ = Math.Abs(Clipper.Area(Clipper.Xor(ours, FromClipper2(theirs), FillRule.EvenOdd)));
        double limit = GetLength(ours);

        if (differ > limit) throw new InvalidOperationException($"The results differ by an area of {differ}, more than {limit}.");
    }

    /// <summary>Throws unless the triangles cover the polygons exactly.</summary>
    public static void CheckCover(Paths64 triangles, Paths64 polygons, string library)
    {
        double differ = Math.Abs(Clipper.Area(Clipper.Xor(Clipper.Union(triangles, FillRule.NonZero), polygons,
            FillRule.EvenOdd)));

        if (differ > 1) throw new InvalidOperationException($"The triangles of {library} miss or exceed the part by {differ}.");
    }

    /// <summary>The length of all edges.</summary>
    public static double GetLength(Paths64 paths)
    {
        double length = 0;

        foreach (Path64 path in paths)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Point64 a = path[i], b = path[(i + 1) % path.Count];
                length += Math.Sqrt(((double)(b.X - a.X) * (b.X - a.X)) + ((double)(b.Y - a.Y) * (b.Y - a.Y)));
            }
        }

        return length;
    }

    public static Path64 ToPolyKerf((long X, long Y)[] points)
    {
        var path = new Path64(points.Length);

        foreach ((long x, long y) in points) path.Add(new Point64(x, y));

        return path;
    }

    public static C2.Path64 ToClipper2((long X, long Y)[] points)
    {
        var path = new C2.Path64(points.Length);

        foreach ((long x, long y) in points) path.Add(new C2.Point64(x, y));

        return path;
    }
}
