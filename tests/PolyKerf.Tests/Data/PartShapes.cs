using System;
using System.Collections.Generic;
using System.Linq;

namespace PolyKerf.Tests.Data;

/// <summary>Shapes like those that get cut from sheets: arcs made of many short edges, holes, slots, and now and then an
/// island in a hole or a hole that touches the outline. They never cross themselves, and have four decimals.</summary>
internal static class PartShapes
{
    public const int Kinds = 6;
    private const double Scale = 10_000;

    /// <summary>Makes a part from its number. The kinds take turns. Outers are counter-clockwise, and holes
    /// clockwise.</summary>
    public static Paths64 Create(long number)
    {
        var random = new Random((int)number);
        List<(double X, double Y)[]> paths = (int)(number % Kinds) switch
        {
            0 => Plate(random),
            1 => Flange(random),
            2 => Gear(random),
            3 => Frame(random),
            4 => Bracket(random),
            _ => ArcBand(random),
        };

        // half of them lie straight, so that many points share a Y
        double angle = random.Next(2) == 0 ? random.Next(4) * Math.PI / 2 : random.NextDouble() * 2 * Math.PI;
        (double sin, double cos) = Math.SinCos(angle);
        (double x, double y) = (random.Next(-500, 500), random.Next(-500, 500));
        var result = new Paths64();

        foreach ((double X, double Y)[] path in paths)
        {
            var rounded = new Path64(path.Select(pt => new Point64(
                Math.Round(((pt.X * cos) - (pt.Y * sin) + x) * Scale), Math.Round(((pt.X * sin) + (pt.Y * cos) + y) * Scale))));
            Geometry.StripDuplicates(rounded, true);
            result.Add(rounded);
        }

        // whole parts can be wound the other way
        if (random.Next(4) == 0) result.ForEach(path => path.Reverse());

        return result;
    }

    // a rectangle with rounded corners and a grid of holes
    private static List<(double X, double Y)[]> Plate(Random random)
    {
        int columns = 1 + random.Next(4), rows = 1 + random.Next(3);
        double width = columns * 30, height = rows * 30;
        List<(double X, double Y)[]> paths = [RoundedRectangle(0, 0, width, height, random.Next(3) * 3, 2 + random.Next(12))];

        for (int i = 0; i < columns * rows; i++)
        {
            double x = (i % columns * 30) + 15, y = (i / columns * 30) + 15, size = 3 + (random.NextDouble() * 9);

            switch (random.Next(6))
            {
                case 0:
                    continue;
                case 1:
                    paths.Add(Reversed(RoundedRectangle(x - size, y - (size / 2), x + size, y + (size / 2), size / 2, 4 + random.Next(12))));
                    break;
                case 2:
                    paths.Add(Reversed(RoundedRectangle(x - size, y - size, x + size, y + size, 0, 1)));
                    break;
                case 3:
                    paths.Add(Reversed(Circle(x, y, size, 8 + random.Next(60), 0)));
                    paths.Add(Circle(x, y, size * 0.6, 6 + random.Next(30), 0)); // an island
                    break;
                default:
                    paths.Add(Reversed(Circle(x, y, size, 8 + random.Next(60), random.Next(2) * random.NextDouble())));
                    break;
            }
        }

        return paths;
    }

    // a disc with a hole in the middle and bolt holes around it
    private static List<(double X, double Y)[]> Flange(Random random)
    {
        double radius = 40 + random.Next(60), bolt = 2 + random.Next(5);
        int bolts = 3 + random.Next(9);
        List<(double X, double Y)[]> paths =
            [Circle(0, 0, radius, 40 + random.Next(160), 0), Reversed(Circle(0, 0, radius * 0.4, 20 + random.Next(100), 0))];

        for (int i = 0; i < bolts; i++)
        {
            (double sin, double cos) = Math.SinCos(2 * Math.PI * i / bolts);
            paths.Add(Reversed(Circle(radius * 0.7 * cos, radius * 0.7 * sin, bolt, 8 + random.Next(24), 0)));
        }

        return paths;
    }

    private static List<(double X, double Y)[]> Gear(Random random)
    {
        int teeth = 8 + random.Next(30), pointsPerSide = 1 + random.Next(3);
        double radius = 30 + random.Next(50);
        var outline = new List<(double X, double Y)>();

        for (int i = 0; i < teeth; i++)
        {
            AddArc(outline, 0, 0, radius, 2 * Math.PI * i / teeth, 2 * Math.PI * (i + 0.45) / teeth, pointsPerSide);
            AddArc(outline, 0, 0, radius * 0.85, 2 * Math.PI * (i + 0.55) / teeth, 2 * Math.PI * (i + 0.9) / teeth, pointsPerSide);
        }

        return [[.. outline], Reversed(Circle(0, 0, radius * 0.3, 12 + random.Next(40), 0))];
    }

    // a thin frame around windows, with parts nested in some of them
    private static List<(double X, double Y)[]> Frame(Random random)
    {
        int windows = 1 + random.Next(4);
        List<(double X, double Y)[]> paths = [RoundedRectangle(0, 0, (windows * 50) + 2, 52, random.Next(2) * 4, 6)];

        for (int i = 0; i < windows; i++)
        {
            double left = (i * 50) + 2;
            paths.Add(Reversed(RoundedRectangle(left, 2, left + 48, 50, random.Next(2) * 3, 5)));

            if (random.Next(2) == 0) continue;

            paths.Add(Circle(left + 24, 26, 15, 20 + random.Next(60), 0));
            paths.Add(Reversed(Circle(left + 24, 26, 8, 10 + random.Next(30), 0)));
        }

        return paths;
    }

    // an L or a U, which can have a hole that touches the outline at one point
    private static List<(double X, double Y)[]> Bracket(Random random)
    {
        double width = 64 + random.Next(60), height = 64 + random.Next(60), arm = 12 + random.Next(12);
        var outline = new List<(double X, double Y)> { (0, 0), (width, 0) };

        if (random.Next(2) == 0)
        {
            outline.Add((width, height));
            outline.Add((width - arm, height));
        }

        // the inner corners are round
        int points = 3 + random.Next(20);

        if (outline.Count > 2) AddArc(outline, width - arm - 8, arm + 8, 8, 0, -Math.PI / 2, points);
        else outline.Add((width, arm));

        AddArc(outline, arm + 8, arm + 8, 8, -Math.PI / 2, -Math.PI, points);
        outline.Add((arm, height));
        outline.Add((0, height));
        List<(double X, double Y)[]> paths = [[.. outline]];

        if (random.Next(2) == 0) paths.Add(Reversed(Circle(arm / 2, height - 10, 4, 8 + random.Next(30), 0)));

        if (random.Next(2) == 0)
        {
            // its tip lies on the outline's lower edge, or on the corner
            double tip = random.Next(2) * 30;
            paths.Add(Reversed([(tip, 0), (tip + 9, 4), (tip + 4, 9)]));
        }

        return paths;
    }

    // a band along an arc, with round ends
    private static List<(double X, double Y)[]> ArcBand(Random random)
    {
        double radius = 40 + random.Next(80), half = 3 + random.Next(10), sweep = 1 + (random.NextDouble() * 4.5);
        int points = 20 + random.Next(150), ends = 4 + random.Next(20);
        (double sin, double cos) = Math.SinCos(sweep);
        var outline = new List<(double X, double Y)>();
        AddArc(outline, 0, 0, radius + half, 0, sweep, points);
        AddArc(outline, radius * cos, radius * sin, half, sweep, sweep + Math.PI, ends);
        AddArc(outline, 0, 0, radius - half, sweep, 0, points);
        AddArc(outline, radius, 0, half, Math.PI, 2 * Math.PI, ends);
        return [[.. outline]];
    }

    private static (double X, double Y)[] RoundedRectangle(double left, double bottom, double right, double top, double radius,
        int points)
    {
        if (radius == 0) return [(left, bottom), (right, bottom), (right, top), (left, top)];

        var path = new List<(double X, double Y)>();
        AddArc(path, right - radius, bottom + radius, radius, -Math.PI / 2, 0, points);
        AddArc(path, right - radius, top - radius, radius, 0, Math.PI / 2, points);
        AddArc(path, left + radius, top - radius, radius, Math.PI / 2, Math.PI, points);
        AddArc(path, left + radius, bottom + radius, radius, Math.PI, 3 * Math.PI / 2, points);
        return [.. path];
    }

    private static (double X, double Y)[] Circle(double x, double y, double radius, int points, double start)
    {
        var path = new List<(double X, double Y)>();
        AddArc(path, x, y, radius, start, start + (2 * Math.PI * (points - 1) / points), points - 1);
        return [.. path];
    }

    private static void AddArc(List<(double X, double Y)> path, double x, double y, double radius, double from, double to,
        int edges)
    {
        for (int i = 0; i <= edges; i++)
        {
            (double sin, double cos) = Math.SinCos(from + ((to - from) * i / edges));
            path.Add((x + (radius * cos), y + (radius * sin)));
        }
    }

    private static (double X, double Y)[] Reversed((double X, double Y)[] path) => [.. path.Reverse()];
}
