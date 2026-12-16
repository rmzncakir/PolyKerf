using System;
using System.Collections.Generic;
using System.Linq;
using PolyKerf.Tests.Data;

namespace PolyKerf.Tests.Engine;

/// <summary>Makes random inputs. The same number gives the same input on every machine.</summary>
internal sealed class RandomInput
{
    // the upstream cases are there for a reason, so inputs close to them reach code that plain random ones don't
    private static readonly ClipCase[] UpstreamCases = new[] { "Polygons.txt", "CppTests.txt", "Lines.txt" }
        .SelectMany(ClipFile.Load)
        .Where(c => c.Subjects.Concat(c.OpenSubjects).Concat(c.Clips).Sum(p => p.Length) <= 200)
        .ToArray();

    private ulong _state;

    private RandomInput(long number) => _state = (ulong)number * 0x9E3779B97F4A7C15;

    /// <summary>Goes through every operation and fill rule in turn, mostly on a 0 to 50 grid.</summary>
    public static ClipInput Create(long number)
    {
        var random = new RandomInput(number);
        ClipInput input = random.Next(22) switch
        {
            < 8 => random.SmallPaths(0, 50),
            < 10 => Scale(random.SmallPaths(0, 50), 10_000),
            10 => random.SmallPaths(0, 8),
            11 => random.SmallPaths(0, 1000),
            12 => random.HugePaths(),
            13 => random.LongPaths(),
            14 => random.Rectangles(),
            15 => random.NearlyParallelEdges(),
            16 => random.ShapesInShapes(),
            17 or 18 => random.EdgesBetweenClusters(),
            _ => random.CloseToUpstreamCase(),
        };

        return input with
        {
            Operation = (ClipType)(1 + number % 4),
            FillRule = (FillRule)(number / 4 % 4),
            PreserveCollinear = random.Next(4) != 0,
            ReverseSolution = random.Next(8) == 0,
        };
    }

    /// <summary>Closed paths on a 0 to 50 grid.</summary>
    public static ClipInput CreateOnGrid(long number) => new RandomInput(number).SmallPaths(0, 50) with
    {
        Operation = (ClipType)(1 + number % 4),
        FillRule = (FillRule)(number / 4 % 4),
        OpenSubjects = [],
    };

    /// <summary>Offsets of every kind, half of them with round joins around polygons.</summary>
    public static OffsetInput CreateOffset(long number)
    {
        ClipInput shapes = Create(number);
        var random = new RandomInput(~number);
        IReadOnlyList<(long X, long Y)[]> first = shapes.Subjects, second = shapes.Clips;

        // what a boolean operation returns is the usual input: outers, and holes wound the other way
        if (random.Next(2) == 0)
        {
            first = random.Merged(shapes.Subjects);
            second = random.Merged(shapes.Clips);
        }

        double delta = random.Delta(first);
        var groups = new List<OffsetPaths>();

        foreach (IReadOnlyList<(long X, long Y)[]> paths in new[] { first, second, shapes.OpenSubjects })
        {
            if (paths.Count == 0) continue;

            bool isUsual = random.Next(2) == 0;
            groups.Add(new OffsetPaths(random.Next(12) == 0 ? [.. paths, [paths[0][0]], paths[0][..2]] : paths,
                isUsual ? JoinType.Round : (JoinType)random.Next(4), isUsual ? EndType.Polygon : (EndType)random.Next(5)));
        }

        double size = Math.Abs(delta);
        return new OffsetInput(groups, delta,
            MiterLimit: random.Next(3) switch { 0 => 2.0, 1 => 0.5 + random.Next(8), _ => 1.0 + random.Next(1000) / 100.0 },
            ArcTolerance: random.Next(6) switch
            {
                0 or 1 => 0.0,
                2 => size < 1_000_000 ? 0.25 : size / 100,
                // around a single point this makes the original build pi * sqrt(size) edges, so millions for a large one
                3 => size < 100_000_000 ? size * (1 + random.Next(4)) : 0.0,
                4 => -1.0,
                _ => size / Math.Pow(10, 1 + random.Next(4)),
            },
            PreserveCollinear: random.Next(4) == 0,
            ReverseSolution: random.Next(8) == 0);
    }

    /// <summary>Two paths of every kind, and now and then with fewer than three points.</summary>
    public static MinkowskiInput CreateMinkowski(long number)
    {
        ClipInput shapes = Create(number);
        var random = new RandomInput(~number);
        List<(long X, long Y)[]> paths = [.. shapes.Subjects, .. shapes.Clips, .. shapes.OpenSubjects];

        // whatever is added up has to stay in range, and every edge meets every other
        (long X, long Y)[] Pick()
        {
            if (paths.Count == 0) return [];

            (long X, long Y)[] path = paths[random.Next(paths.Count)];
            int length = random.Next(16) == 0 ? random.Next(3) : random.Next(8) == 0 ? 60 : 12;
            path = path.Take(length).Select(pt => (pt.X / 2, pt.Y / 2)).ToArray();

            if (path.Length > 2 && random.Next(4) == 0) path = ConvexHull(path);
            if (random.Next(2) == 0) Array.Reverse(path);

            return path;
        }

        return new MinkowskiInput(Pick(), Pick(), IsSum: random.Next(2) == 0, IsClosed: random.Next(3) != 0);
    }

    // wound counter-clockwise, without the points that lie on its edges
    private static (long X, long Y)[] ConvexHull((long X, long Y)[] path)
    {
        Point64[] sorted = path.Select(pt => new Point64(pt.X, pt.Y)).Distinct().OrderBy(pt => (pt.X, pt.Y)).ToArray();

        List<Point64> Half(IEnumerable<Point64> points)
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

    // from too small to count, to more than the shapes can take, and now and then out of range
    private double Delta(IReadOnlyList<(long X, long Y)[]> paths)
    {
        double size = paths.Count == 0 ? 50 : Math.Max(1,
            paths.Max(p => p.Max(pt => (double)pt.X)) - paths.Min(p => p.Min(pt => (double)pt.X)));
        double delta = Next(12) switch
        {
            0 => Next(100) / 100.0,
            1 => 0.5,
            2 or 3 => 1 + Next(5),
            4 or 5 => 1 + Next(500) / 100.0,
            6 => size / 2,
            7 => size * (1 + Next(100) / 50.0),
            8 => Next(8) == 0 ? Math.Pow(2, 40 + Next(22)) : size / 10,
            _ => size * Next(1000) / 4000.0,
        };
        return Next(2) == 0 ? delta : -delta;
    }

    private List<(long X, long Y)[]> Merged(IReadOnlyList<(long X, long Y)[]> paths)
    {
        Paths64 merged = Clipper.Union(ClipInput.ToPaths64(paths), FillRule.NonZero);
        bool reverse = Next(4) == 0;

        if (reverse) foreach (Path64 path in merged) path.Reverse();

        return merged.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray()).ToList();
    }

    /// <summary>Scaled by 10,000, the grid is what four decimals make of it.</summary>
    public static ClipInput Scale(ClipInput input, long scale)
    {
        List<(long X, long Y)[]> Scaled(IReadOnlyList<(long X, long Y)[]> paths) =>
            paths.Select(path => path.Select(pt => (pt.X * scale, pt.Y * scale)).ToArray()).ToList();

        return input with
        {
            Subjects = Scaled(input.Subjects),
            OpenSubjects = Scaled(input.OpenSubjects),
            Clips = Scaled(input.Clips),
        };
    }

    private static ClipInput Input(List<(long X, long Y)[]> subjects, List<(long X, long Y)[]> open,
        List<(long X, long Y)[]> clips) => new(ClipType.Union, FillRule.NonZero, subjects, open, clips);

    // coarse grids force shared points, overlapping edges and crossings that round onto other edges
    private ClipInput SmallPaths(long min, long max) => Input(
        Paths(1 + Next(4), 3, 9, min, max),
        Paths(Next(6) == 0 ? 1 + Next(2) : 0, 2, 6, min, max),
        Paths(Next(4), 3, 9, min, max));

    private ClipInput HugePaths()
    {
        long max = Next(4) switch
        {
            0 => 30_000_000,
            1 => 1L << 44,
            2 => 1L << 50,
            _ => Geometry.MaxCoord,
        };
        return Next(5) == 0 ? SmallPaths(max - 50, max) : SmallPaths(-max, max);
    }

    private ClipInput LongPaths()
    {
        long max = 20 + Next(400);
        return Input(Paths(1 + Next(2), 10, 60, 0, max), [], Paths(Next(3), 10, 40, 0, max));
    }

    // many horizontals at the same height, with sides that touch
    private ClipInput Rectangles()
    {
        int grid = 4 + Next(12);

        List<(long X, long Y)[]> Make(int count)
        {
            var paths = new List<(long X, long Y)[]>(count);

            for (int i = 0; i < count; i++)
            {
                long x = Next(grid), y = Next(grid), w = 1 + Next(5), h = 1 + Next(5);
                (long X, long Y)[] path = [(x, y), (x + w, y), (x + w, y + h), (x, y + h)];

                if (Next(6) == 0) path[2].Y++;
                if (Next(2) == 0) Array.Reverse(path);

                paths.Add(path);
            }

            return paths;
        }

        return Input(Make(3 + Next(25)), [], Make(Next(15)));
    }

    private ClipInput NearlyParallelEdges()
    {
        long width = 100L << Next(40);
        long height = 2 + Next(60);
        bool isUpright = Next(3) == 0;

        List<(long X, long Y)[]> Make(int count)
        {
            var paths = new List<(long X, long Y)[]>(count);

            for (int i = 0; i < count; i++)
            {
                var path = new (long X, long Y)[3 + Next(5)];

                for (int j = 0; j < path.Length; j++)
                {
                    long along = (Next(2) == 0 ? 0 : width) + Next(4);
                    long across = Next((int)height);
                    path[j] = isUpright ? (across, along) : (along, across);
                }

                paths.Add(path);
            }

            return paths;
        }

        return Input(Make(1 + Next(4)), [], Make(Next(4)));
    }

    // Edges that nearly meet at both ends. They are either about as flat as the engine's limit for a flat edge, or so
    // long that rounding in double can take a crossing past the ends of both.
    private ClipInput EdgesBetweenClusters()
    {
        bool isHuge = Next(2) == 0;
        long height = isHuge ? (1L << 53) + Between(0, 5L << 52) : 2 + Next(40);
        long spreadX = isHuge ? 1L << Next(12) : 200, spreadY = 1 + Next(isHuge ? 6 : 2);
        var clusters = new (long X, long Y)[3];

        for (int i = 0; i < clusters.Length; i++)
        {
            clusters[i] = isHuge
                ? (Between(5000 - Geometry.MaxCoord, Geometry.MaxCoord - 5000), (i - 1) * height)
                : (Between(0, height * (60 + Next(120))), Between(0, height));
        }

        List<(long X, long Y)[]> Make(int count)
        {
            var paths = new List<(long X, long Y)[]>(count);

            for (int i = 0; i < count; i++)
            {
                var path = new (long X, long Y)[3 + Next(5)];

                for (int j = 0; j < path.Length; j++)
                {
                    (long x, long y) = clusters[Next(clusters.Length)];
                    path[j] = (x + Between(-spreadX, spreadX), y + Between(-spreadY, spreadY));
                }

                paths.Add(path);
            }

            return paths;
        }

        return Input(Make(1 + Next(6)), [], Make(Next(5)));
    }

    // a mesh of shared borders, holes that touch and islands inside them
    private ClipInput ShapesInShapes()
    {
        int scale = 1 + Next(30);
        var subjects = new List<(long X, long Y)[]>();
        var clips = new List<(long X, long Y)[]>();

        for (int cell = 0; cell < 1 + Next(4); cell++)
        {
            long left = Next(3) * 20, top = Next(3) * 20;
            int corners = 3 + Next(8);

            for (int ring = 0; ring < 1 + Next(6); ring++)
            {
                double size = 10.0 - 1.5 * ring;
                var path = new (long X, long Y)[corners];

                for (int i = 0; i < corners; i++)
                {
                    // a square walked at even steps, which needs no trigonometry and so is the same everywhere
                    double at = 4.0 * i / corners;
                    int side = (int)at;
                    double along = 2 * (at - side) - 1;
                    (double dx, double dy) = side switch
                    {
                        0 => (along, -1.0),
                        1 => (1.0, along),
                        2 => (-along, 1.0),
                        _ => (-1.0, -along),
                    };
                    path[i] = (scale * (left + (long)(size * dx)) + Next(2), scale * (top + (long)(size * dy)) + Next(2));
                }

                if (Next(2) == 0) Array.Reverse(path);

                (Next(4) == 0 ? clips : subjects).Add(path);
            }
        }

        if (subjects.Count == 0) (subjects, clips) = (clips, subjects);

        return Input(subjects, [], clips);
    }

    private ClipInput CloseToUpstreamCase()
    {
        ClipCase source = UpstreamCases[Next(UpstreamCases.Length)];
        int reach = Next(3);
        int rarity = 1 + Next(6);
        long divisor = Next(3) == 0 ? 1 + Next(20) : 1;

        List<(long X, long Y)[]> Change(IReadOnlyList<(long X, long Y)[]> paths) => paths
            .Where(_ => Next(12) != 0)
            .Select(path => path.Select(pt => (Move(pt.X), Move(pt.Y))).ToArray())
            .ToList();

        long Move(long value) =>
            Math.Clamp(value / divisor + (Next(rarity) == 0 ? Next(2 * reach + 1) - reach : 0),
                -Geometry.MaxCoord, Geometry.MaxCoord);

        return Input(Change(source.Subjects), Change(source.OpenSubjects), Change(source.Clips));
    }

    private List<(long X, long Y)[]> Paths(int count, int minPoints, int maxPoints, long min, long max)
    {
        var paths = new List<(long X, long Y)[]>(count);

        for (int i = 0; i < count; i++)
        {
            var path = new (long X, long Y)[minPoints + Next(maxPoints - minPoints + 1)];

            for (int j = 0; j < path.Length; j++)
            {
                path[j] = (Between(min, max), Between(min, max));

                // horizontal and vertical edges have code of their own in the sweep
                if (j > 0 && Next(5) == 0) path[j].Y = path[j - 1].Y;
                else if (j > 0 && Next(8) == 0) path[j].X = path[j - 1].X;
            }

            paths.Add(path);
        }

        return paths;
    }

    private int Next(int limit) => (int)(Next() % (ulong)limit);

    private long Between(long min, long max) => min + (long)(Next() % (ulong)(max - min + 1));

    // SplitMix64
    private ulong Next()
    {
        ulong z = _state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
}
