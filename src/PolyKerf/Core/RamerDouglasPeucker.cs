/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)                   *
*******************************************************************************/

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PolyKerf;

/// <summary>Leaves out points that lie close to the straight line between the points kept.</summary>
internal static class RamerDouglasPeucker
{
    private interface IMetric<T>
    {
        static abstract double DistanceFromLineSqrd(T pt, T line1, T line2);
    }

    /// <summary>Adds the points of a path that are kept to an empty result.</summary>
    public static void Simplify(Path64 path, double epsilon, Path64 result) =>
        Simplify<Point64, IntegerMetric>(path, epsilon, result);

    /// <inheritdoc cref="Simplify(Path64, double, Path64)"/>
    public static void Simplify(PathD path, double epsilon, PathD result) =>
        Simplify<PointD, FloatingMetric>(path, epsilon, result);

    private static void Simplify<T, TMetric>(List<T> path, double epsilon, List<T> result)
        where T : struct, IEquatable<T> where TMetric : IMetric<T>
    {
        if (path.Count < 5)
        {
            result.AddRange(path);
            return;
        }

        bool[] flags = FindKept<T, TMetric>(CollectionsMarshal.AsSpan(path), epsilon * epsilon);

        for (int i = 0; i < flags.Length; i++)
            if (flags[i]) result.Add(path[i]);
    }

    private static bool[] FindKept<T, TMetric>(ReadOnlySpan<T> path, double epsSqrd)
        where T : struct, IEquatable<T> where TMetric : IMetric<T>
    {
        var flags = new bool[path.Length];
        int begin = 0;
        int end = path.Length - 1;
        flags[begin] = true;
        flags[end] = true;

        // A split can peel off a single point, so the first half goes on in place and the second half waits on the heap
        var waiting = new Stack<(int Begin, int End)>();

        while (true)
        {
            int idx = 0;
            double maxD = 0;

            while (end > begin && path[begin].Equals(path[end])) flags[end--] = false;

            for (int i = begin + 1; i < end; i++)
            {
                double d = TMetric.DistanceFromLineSqrd(path[i], path[begin], path[end]);

                if (d <= maxD) continue;

                maxD = d;
                idx = i;
            }

            bool first = false, second = false;

            if (idx != 0 && maxD > epsSqrd)
            {
                flags[idx] = true;
                first = idx > begin + 1;
                second = idx < end - 1;

                if (first && second) waiting.Push((idx, end));
            }

            if (first) end = idx;
            else if (second) begin = idx;
            else if (waiting.TryPop(out (int Begin, int End) next)) (begin, end) = next;
            else return flags;
        }
    }

    private readonly struct IntegerMetric : IMetric<Point64>
    {
        public static double DistanceFromLineSqrd(Point64 pt, Point64 line1, Point64 line2) =>
            Geometry.PerpendicDistFromLineSqrd(pt, line1, line2);
    }

    private readonly struct FloatingMetric : IMetric<PointD>
    {
        public static double DistanceFromLineSqrd(PointD pt, PointD line1, PointD line2) =>
            Geometry.PerpendicDistFromLineSqrd(pt, line1, line2);
    }
}
