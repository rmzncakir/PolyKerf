/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.core.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)              *
*******************************************************************************/

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PolyKerf;

/// <summary>The geometric tests and constructions the engine is built on.</summary>
internal static class Geometry
{
    /// <summary>The largest coordinate magnitude for which the engine's sums and differences can't overflow.</summary>
    public const long MaxCoord = long.MaxValue >> 2;

    public static ArgumentOutOfRangeException OutOfRange(string parameterName, string value) =>
        new(parameterName, value, "A coordinate isn't a number or exceeds the permitted range.");

    /// <exception cref="ArgumentOutOfRangeException">A coordinate is too large.</exception>
    public static void CheckRange(Path64 path, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(path, parameterName);

        foreach (Point64 pt in path)
        {
            if (pt.X is < -MaxCoord or > MaxCoord || pt.Y is < -MaxCoord or > MaxCoord)
                throw OutOfRange(parameterName, pt.ToString());
        }
    }

    /// <summary>Rounds halves to even, as C++ does with its default rounding mode.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long RoundToInt64(double val) => (long)Math.Round(val);

    public static int TriSign(long x) => Math.Sign(x);

    /// <summary>Returns 1, 0 or -1 as a * b is greater than, equal to or less than c * d.</summary>
    public static int CompareProducts(long a, long b, long c, long d)
    {
        // In doubles each product is within 3.0001 roundings of the exact one, relative to its size, and the difference
        // adds one more. Beyond 1e-15 of their sum the sign is certain, which decides nearly every case.
        double ab = (double)a * b, cd = (double)c * d, difference = ab - cd;

        if (Math.Abs(difference) > 1e-15 * (Math.Abs(ab) + Math.Abs(cd))) return difference > 0 ? 1 : -1;

        long abHi = Math.BigMul(a, b, out long abLo);
        long cdHi = Math.BigMul(c, d, out long cdLo);

        if (abHi != cdHi) return abHi > cdHi ? 1 : -1;

        return ((ulong)abLo).CompareTo((ulong)cdLo);
    }

    public static int CrossProductSign(Point64 pt1, Point64 pt2, Point64 pt3) =>
        CompareProducts(pt2.X - pt1.X, pt3.Y - pt2.Y, pt2.Y - pt1.Y, pt3.X - pt2.X);

    public static bool IsCollinear(Point64 pt1, Point64 sharedPt, Point64 pt2) =>
        CrossProductSign(pt1, sharedPt, pt2) == 0;

    public static double CrossProduct(Point64 pt1, Point64 pt2, Point64 pt3) =>
        (double)(pt2.X - pt1.X) * (pt3.Y - pt2.Y) - (double)(pt2.Y - pt1.Y) * (pt3.X - pt2.X);

    public static double DotProduct(Point64 pt1, Point64 pt2, Point64 pt3) =>
        (double)(pt2.X - pt1.X) * (pt3.X - pt2.X) + (double)(pt2.Y - pt1.Y) * (pt3.Y - pt2.Y);

    public static double Sqr(double val) => val * val;

    public static double DistanceSqr(Point64 pt1, Point64 pt2) => Sqr(pt1.X - pt2.X) + Sqr(pt1.Y - pt2.Y);

    public static Point64 MidPoint(Point64 p1, Point64 p2) => new((p1.X + p2.X) / 2, (p1.Y + p2.Y) / 2);

    public static double PerpendicDistFromLineSqrd(Point64 pt, Point64 line1, Point64 line2)
    {
        double a = pt.X - line1.X;
        double b = pt.Y - line1.Y;
        double c = line2.X - line1.X;
        double d = line2.Y - line1.Y;

        if (c == 0 && d == 0) return 0;

        return Sqr(a * d - c * b) / (c * c + d * d);
    }

    public static double PerpendicDistFromLineSqrd(PointD pt, PointD line1, PointD line2)
    {
        double a = pt.x - line1.x;
        double b = pt.y - line1.y;
        double c = line2.x - line1.x;
        double d = line2.y - line1.y;

        if (c == 0 && d == 0) return 0;

        return Sqr(a * d - c * b) / (c * c + d * d);
    }

    // summed two edges at a time in this order, so it rounds as Clipper2's does
    public static double Area(Path64 path)
    {
        ReadOnlySpan<Point64> pts = CollectionsMarshal.AsSpan(path);

        if (pts.Length < 3) return 0;

        double a = 0;
        Point64 prev = pts[^1];

        foreach (Point64 pt in pts)
        {
            a += (double)checked(prev.Y + pt.Y) * checked(prev.X - pt.X);
            prev = pt;
        }

        return a * 0.5;
    }

    public static double Area(PathD path)
    {
        ReadOnlySpan<PointD> pts = CollectionsMarshal.AsSpan(path);

        if (pts.Length < 3) return 0;

        double a = 0;
        PointD prev = pts[^1];

        foreach (PointD pt in pts)
        {
            a += (prev.y + pt.y) * (prev.x - pt.x);
            prev = pt;
        }

        return a * 0.5;
    }

    public static double Area(Paths64 paths)
    {
        double a = 0;

        foreach (Path64 path in paths) a += Area(path);

        return a;
    }

    public static Rect64 GetBounds(Path64 path)
    {
        Rect64 result = Rect64.Invalid;
        AddToBounds(ref result, path);
        return result;
    }

    public static void AddToBounds(ref Rect64 bounds, Path64 path)
    {
        foreach (Point64 p in path)
        {
            if (p.X < bounds.left) bounds.left = p.X;
            if (p.X > bounds.right) bounds.right = p.X;
            if (p.Y < bounds.top) bounds.top = p.Y;
            if (p.Y > bounds.bottom) bounds.bottom = p.Y;
        }
    }

    // Min and Max pass on a NaN, where comparing would skip it
    public static void AddToBounds(ref RectD bounds, PathD path)
    {
        foreach (PointD p in path)
        {
            bounds.left = Math.Min(bounds.left, p.x);
            bounds.right = Math.Max(bounds.right, p.x);
            bounds.top = Math.Min(bounds.top, p.y);
            bounds.bottom = Math.Max(bounds.bottom, p.y);
        }
    }

    public static void StripDuplicates(Path64 path, bool isClosedPath)
    {
        int count = 0;

        for (int i = 0; i < path.Count; i++)
        {
            if (count == 0 || path[i] != path[count - 1]) path[count++] = path[i];
        }

        if (isClosedPath)
            while (count > 1 && path[count - 1] == path[0]) count--;

        path.RemoveRange(count, path.Count - count);
    }

    /// <summary>Finds where two segments' lines cross. The point is kept within the first segment, but it may lie
    /// outside the second. Returns false for parallel segments.</summary>
    public static bool GetLineIntersectPt(Point64 seg1a, Point64 seg1b, Point64 seg2a, Point64 seg2b, out Point64 ip)
    {
        // segments are evaluated from their bottom end, as the sweep does, so that
        // a shared edge rounds to the same point whichever way round it is given
        bool rev1 = seg1b.Y > seg1a.Y || (seg1b.Y == seg1a.Y && seg1b.X < seg1a.X);
        bool rev2 = seg2b.Y > seg2a.Y || (seg2b.Y == seg2a.Y && seg2b.X < seg2a.X);
        Point64 ln1a = rev1 ? seg1b : seg1a;
        Point64 ln1b = rev1 ? seg1a : seg1b;
        Point64 ln2a = rev2 ? seg2b : seg2a;
        Point64 ln2b = rev2 ? seg2a : seg2b;

        // https://en.wikipedia.org/wiki/Line%E2%80%93line_intersection
        double dx1 = ln1b.X - ln1a.X;
        double dy1 = ln1b.Y - ln1a.Y;
        double dx2 = ln2b.X - ln2a.X;
        double dy2 = ln2b.Y - ln2a.Y;
        double det = dy1 * dx2 - dy2 * dx1;

        if (det == 0.0)
        {
            ip = default;
            return false;
        }

        double t = ((ln1a.X - ln2a.X) * dy2 - (ln1a.Y - ln2a.Y) * dx2) / det;

        if (t <= 0.0)
        {
            ip = ln1a;
            return true;
        }

        if (t >= 1.0)
        {
            ip = ln1b;
            return true;
        }

        // rounding rather than truncating toward zero keeps 'ip' within half a unit, and
        // rounding the absolute value resolves an exact tie the same way for any segment
        ip = new Point64(RoundToInt64(ln1a.X + t * dx1), RoundToInt64(ln1a.Y + t * dy1));

        // an end of one segment within half a unit of the other's line is the crossing as nearly
        // as rounding can place it, so a crossing rounded beside it takes that end rather than
        // leave near coincident edges a vertex a unit away. A unit's move can reshape what short
        // segments bound, so they keep the rounded crossing
        const double minSnapLen = 8.0;
        double len1 = Math.Sqrt(dx1 * dx1 + dy1 * dy1);
        double len2 = Math.Sqrt(dx2 * dx2 + dy2 * dy2);

        if (len1 < minSnapLen || len2 < minSnapLen) return true;

        Point64 crossing = ip;
        long nearestDist = 3; // more than the largest distance a snap may cover
        TrySnap(ln1a, ln2a, dx2, dy2, len2, crossing, ref ip, ref nearestDist);
        TrySnap(ln1b, ln2a, dx2, dy2, len2, crossing, ref ip, ref nearestDist);
        TrySnap(ln2a, ln1a, dx1, dy1, len1, crossing, ref ip, ref nearestDist);
        TrySnap(ln2b, ln1a, dx1, dy1, len1, crossing, ref ip, ref nearestDist);
        return true;
    }

    /// <summary>Finds where two segments' lines cross, without rounding. The point is kept within the first segment, but
    /// it may lie outside the second. Returns false for parallel segments.</summary>
    public static bool GetLineIntersectPt(PointD ln1a, PointD ln1b, PointD ln2a, PointD ln2b, out PointD ip)
    {
        double dx1 = ln1b.x - ln1a.x;
        double dy1 = ln1b.y - ln1a.y;
        double dx2 = ln2b.x - ln2a.x;
        double dy2 = ln2b.y - ln2a.y;
        double det = dy1 * dx2 - dy2 * dx1;

        if (det == 0.0)
        {
            ip = default;
            return false;
        }

        double t = ((ln1a.x - ln2a.x) * dy2 - (ln1a.y - ln2a.y) * dx2) / det;
        ip = t <= 0.0 ? ln1a : t >= 1.0 ? ln1b : new PointD(ln1a.x + t * dx1, ln1a.y + t * dy1);
        return true;
    }

    private static void TrySnap(Point64 end, Point64 org, double dx, double dy, double len,
        Point64 crossing, ref Point64 ip, ref long nearestDist)
    {
        long ex = Math.Abs(end.X - crossing.X);
        long ey = Math.Abs(end.Y - crossing.Y);

        if (ex > 1 || ey > 1 || ex + ey >= nearestDist) return;

        if (Math.Abs(dx * (end.Y - org.Y) - dy * (end.X - org.X)) > 0.5 * len) return;

        ip = end;
        nearestDist = ex + ey;
    }

    /// <summary>Whether two segments cross. Touching at an end point doesn't count.</summary>
    public static bool SegmentsIntersect(Point64 seg1a, Point64 seg1b, Point64 seg2a, Point64 seg2b)
    {
        double dy1 = seg1b.Y - seg1a.Y;
        double dx1 = seg1b.X - seg1a.X;
        double dy2 = seg2b.Y - seg2a.Y;
        double dx2 = seg2b.X - seg2a.X;
        double cp = dy1 * dx2 - dy2 * dx1;

        if (cp == 0) return false; // ie parallel segments

        double t = (seg1a.X - seg2a.X) * dy2 - (seg1a.Y - seg2a.Y) * dx2;

        if (t == 0) return false;

        if (t > 0)
        {
            if (cp < 0 || t >= cp) return false;
        }
        else if (cp > 0 || t <= cp)
        {
            return false;
        }

        t = (seg1a.X - seg2a.X) * dy1 - (seg1a.Y - seg2a.Y) * dx1;

        if (t == 0) return false;

        return t > 0 ? cp > 0 && t < cp : cp < 0 && t > cp;
    }

    public static Point64 GetClosestPointOnSegment(Point64 offPt, Point64 seg1, Point64 seg2)
    {
        if (seg1 == seg2) return seg1;

        double dx = seg2.X - seg1.X;
        double dy = seg2.Y - seg1.Y;
        double q = ((offPt.X - seg1.X) * dx + (offPt.Y - seg1.Y) * dy) / (Sqr(dx) + Sqr(dy));

        if (q < 0) q = 0;
        else if (q > 1) q = 1;

        return new Point64(seg1.X + RoundToInt64(q * dx), seg1.Y + RoundToInt64(q * dy));
    }

    public static PointInPolygonResult PointInPolygon(Point64 pt, Path64 path)
    {
        ReadOnlySpan<Point64> polygon = CollectionsMarshal.AsSpan(path);

        if (polygon.Length < 3) return PointInPolygonResult.IsOutside;

        int first = 0;
        int end = polygon.Length;

        while (first != end && polygon[first].Y == pt.Y) first++;

        if (first == end) return PointInPolygonResult.IsOutside; // not a proper polygon

        bool isInside = false;
        bool isAbove = polygon[first].Y < pt.Y;
        bool startingAbove = isAbove;
        int curr = first + 1;

        while (true)
        {
            if (curr == end)
            {
                if (end == first || first == 0) break;

                end = first;
                curr = 0;
            }

            if (isAbove)
                while (curr != end && polygon[curr].Y < pt.Y) curr++;
            else
                while (curr != end && polygon[curr].Y > pt.Y) curr++;

            if (curr == end) continue;

            Point64 c = polygon[curr];
            Point64 p = polygon[curr == 0 ? polygon.Length - 1 : curr - 1];

            if (c.Y == pt.Y)
            {
                if (c.X == pt.X || (c.Y == p.Y && (pt.X < p.X) != (pt.X < c.X))) return PointInPolygonResult.IsOn;

                curr++;

                if (curr == first) break;

                continue;
            }

            if (pt.X < c.X && pt.X < p.X)
            {
                // only edges crossing on the left matter
            }
            else if (pt.X > p.X && pt.X > c.X)
            {
                isInside = !isInside;
            }
            else
            {
                int d = CrossProductSign(p, c, pt);

                if (d == 0) return PointInPolygonResult.IsOn;
                if ((d < 0) == isAbove) isInside = !isInside;
            }

            isAbove = !isAbove;
            curr++;
        }

        if (isAbove != startingAbove)
        {
            if (curr == polygon.Length) curr = 0;

            int d = CrossProductSign(polygon[curr == 0 ? polygon.Length - 1 : curr - 1], polygon[curr], pt);

            if (d == 0) return PointInPolygonResult.IsOn;
            if ((d < 0) == isAbove) isInside = !isInside;
        }

        return isInside ? PointInPolygonResult.IsInside : PointInPolygonResult.IsOutside;
    }

    /// <summary>Whether path2 contains path1. The paths mustn't cross, except for tiny crossings left by rounding.</summary>
    public static bool Path2ContainsPath1(Path64 path1, Path64 path2)
    {
        PointInPolygonResult pip = PointInPolygonResult.IsOn;

        foreach (Point64 pt in path1)
        {
            PointInPolygonResult result = PointInPolygon(pt, path2);

            if (result == PointInPolygonResult.IsOn) continue;
            if (result == pip) return pip == PointInPolygonResult.IsInside;

            pip = result;
        }

        if (pip != PointInPolygonResult.IsInside) return false;

        // likely contained, but check the middle too
        return PointInPolygon(GetBounds(path1).MidPoint(), path2) == PointInPolygonResult.IsInside;
    }
}
