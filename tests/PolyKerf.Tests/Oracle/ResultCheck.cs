using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using PolyKerf.Tests.Data;
using Xunit;

namespace PolyKerf.Tests.Oracle;

/// <summary>Decides which of two results of a boolean operation is right where they differ.</summary>
/// <remarks>Takes evenly spread points in the paths that only one of the results has, and works out the winding numbers
/// around them with integers of any size, so this is exact for every point, even with the largest coordinates.</remarks>
internal static class ResultCheck
{
    // the points of a triangle are where the lines that divide its sides into this many parts cross
    private const int FirstDivision = 24, LastDivision = 384;

    /// <returns>How much more of the paths that differ is right in the first result than in the second, from -1 to 1. 0 if
    /// the results don't differ.</returns>
    /// <param name="input">The operation.</param>
    /// <param name="first">A result in the form of <see cref="CppClipper.Run(ClipInput)"/>, or of
    /// <see cref="CppClipper.RunTree"/>.</param>
    /// <param name="second">Another one.</param>
    public static double Compare(ClipInput input, long[] first, long[] second)
    {
        List<(long X, long Y)[]> paths1 = GetPaths(first), paths2 = GetPaths(second);
        HashSet<string> names1 = [.. paths1.Select(GetName)], names2 = [.. paths2.Select(GetName)];
        List<(long X, long Y)[]> differing =
            [.. paths1.Where(path => !names2.Contains(GetName(path))), .. paths2.Where(path => !names1.Contains(GetName(path)))];

        // a close decision needs more points
        for (int division = FirstDivision; ; division *= 2)
        {
            double gain = 0, total = 0;

            foreach ((long X, long Y)[] path in differing)
            {
                for (int i = 2; i < path.Length; i++)
                {
                    ((long X, long Y) a, (long X, long Y) b, (long X, long Y) c) = (path[0], path[i - 1], path[i]);
                    double area = Math.Abs((double)((((Int128)b.X - a.X) * ((Int128)c.Y - a.Y)) - (((Int128)b.Y - a.Y) * ((Int128)c.X - a.X))));
                    int right = 0, count = 0;

                    foreach ((Int128 X, Int128 Y) pt in GetPoints(a, b, c, division))
                    {
                        bool isFilled = IsFilled(input, pt, division);
                        bool isFirstRight = IsOdd(paths1, pt, division) == isFilled, isSecondRight = IsOdd(paths2, pt, division) == isFilled;
                        right += (isFirstRight ? 1 : 0) - (isSecondRight ? 1 : 0);
                        count++;
                    }

                    gain += area * right / count;
                    total += area;
                }
            }

            if (total == 0) return 0;
            if (Math.Abs(gain) > 3 * total / division || division >= LastDivision) return gain / total;
        }
    }

    /// <summary>The closed paths of a result, without the structure of a tree.</summary>
    public static List<(long X, long Y)[]> GetPaths(long[] result)
    {
        var paths = new List<(long X, long Y)[]>();

        // the length and the number of paths come first, and before each path its number of points and of children
        for (int i = 2; i < result.Length;)
        {
            var path = new (long X, long Y)[result[i]];
            i += 2;

            for (int k = 0; k < path.Length; k++, i += 2) path[k] = (result[i], result[i + 1]);

            paths.Add(path);
        }

        return paths;
    }

    /// <summary>Counts the paths of a tree that should be an outer and are wound like a hole, or the other way round.</summary>
    /// <param name="tree">A result in the form of <see cref="CppClipper.RunTree"/>.</param>
    /// <param name="isReversed">Whether the outers are wound clockwise.</param>
    public static int CountMisplaced(long[] tree, bool isReversed)
    {
        List<(long X, long Y)[]> paths = GetPaths(tree);
        int next = 0, misplaced = 0;
        long start = 2;

        for (long i = 0; i < tree[1]; i++) Check(isHole: false);

        Assert.Equal(paths.Count, next);
        return misplaced;

        void Check(bool isHole)
        {
            (long X, long Y)[] path = paths[next++];
            long children = tree[start + 1];
            start += 2 + (2 * path.Length);

            if (Geometry.Area(ClipInput.ToPaths64([path])) > 0 == (isHole != isReversed)) misplaced++;

            for (long i = 0; i < children; i++) Check(!isHole);
        }
    }

    private static string GetName((long X, long Y)[] path) => string.Join(' ', path.Order());

    // multiplied by the number of divisions, so they are whole numbers
    private static IEnumerable<(Int128 X, Int128 Y)> GetPoints((long X, long Y) a, (long X, long Y) b, (long X, long Y) c, int division)
    {
        for (int i = 1; i < division - 1; i++)
        {
            for (int j = 1; i + j < division; j++)
            {
                Int128 k = division - i - j;
                yield return ((i * (Int128)a.X) + (j * (Int128)b.X) + (k * c.X), (i * (Int128)a.Y) + (j * (Int128)b.Y) + (k * c.Y));
            }
        }
    }

    private static bool IsFilled(ClipInput input, (Int128 X, Int128 Y) pt, int scale)
    {
        bool inSubject = IsFilled(input.FillRule, Winding(input.Subjects, pt, scale));
        bool inClip = IsFilled(input.FillRule, Winding(input.Clips, pt, scale));

        return input.Operation switch
        {
            ClipType.Intersection => inSubject && inClip,
            ClipType.Union => inSubject || inClip,
            ClipType.Difference => inSubject && !inClip,
            ClipType.Xor => inSubject != inClip,
            _ => throw new ArgumentOutOfRangeException(nameof(input)),
        };
    }

    private static bool IsFilled(FillRule fillRule, int winding) => fillRule switch
    {
        FillRule.EvenOdd => winding % 2 != 0,
        FillRule.NonZero => winding != 0,
        FillRule.Positive => winding > 0,
        FillRule.Negative => winding < 0,
        _ => throw new ArgumentOutOfRangeException(nameof(fillRule)),
    };

    // outers and holes follow each other from the outside in
    private static bool IsOdd(List<(long X, long Y)[]> paths, (Int128 X, Int128 Y) pt, int scale) => Winding(paths, pt, scale) % 2 != 0;

    private static int Winding(IReadOnlyList<(long X, long Y)[]> paths, (Int128 X, Int128 Y) pt, int scale)
    {
        int winding = 0;

        foreach ((long X, long Y)[] path in paths)
        {
            for (int i = 0; i < path.Length; i++)
            {
                (long X, long Y) from = path[i], to = path[(i + 1) % path.Length];
                Int128 ax = scale * (Int128)from.X, ay = scale * (Int128)from.Y, bx = scale * (Int128)to.X, by = scale * (Int128)to.Y;

                if (ay <= pt.Y == by <= pt.Y || (ax <= pt.X && bx <= pt.X)) continue;

                // the edge crosses the line that goes from the point to the right, if it isn't to its left there
                if (ax <= pt.X || bx <= pt.X)
                {
                    BigInteger side = ((BigInteger)(bx - ax) * (BigInteger)(pt.Y - ay)) - ((BigInteger)(pt.X - ax) * (BigInteger)(by - ay));

                    if (side.Sign == 0 || side.Sign > 0 != by > ay) continue;
                }

                winding += by > ay ? 1 : -1;
            }
        }

        return winding;
    }
}
