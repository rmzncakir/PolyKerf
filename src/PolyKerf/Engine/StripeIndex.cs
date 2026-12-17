/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <summary>Sorts a ring's edges into horizontal stripes, so a point-in-polygon test only scans the stripe at the
/// point's height. After KiCad's POLY_YSTRIPES_INDEX.</summary>
internal sealed class StripeIndex
{
    private readonly record struct StripeEdge(Point64 A, Point64 B);

    private readonly List<StripeEdge> _edges;
    private readonly List<int>[] _stripes = [];
    private readonly long _yMin;
    private readonly long _stripeHeight = 1;

    public StripeIndex(OutPt? op) : this(EdgesOf(op))
    {
    }

    public StripeIndex(Path64 path) : this(EdgesOf(path))
    {
    }

    private StripeIndex(List<StripeEdge> edges)
    {
        _edges = edges;

        if (_edges.Count == 0) return;

        _yMin = _edges[0].A.Y;
        long yMax = _yMin;

        foreach (StripeEdge e in _edges)
        {
            _yMin = Math.Min(_yMin, Math.Min(e.A.Y, e.B.Y));
            yMax = Math.Max(yMax, Math.Max(e.A.Y, e.B.Y));
        }

        // Brute force calls every point outside a zero-height ring, even one on the ring,
        // so decline it rather than answer IsOn.
        if (yMax == _yMin)
        {
            _edges.Clear();
            return;
        }

        int stripeCount = Math.Clamp((int)Math.Sqrt(_edges.Count), 1, 65536);
        _stripes = new List<int>[stripeCount];
        _stripeHeight = (yMax - _yMin + stripeCount - 1) / stripeCount;

        // Decline rings whose edges each span many stripes (tall "comb" edges); indexing loses to brute force there.
        long totalRefs = 0;

        foreach (StripeEdge e in _edges)
            totalRefs += YToStripe(Math.Max(e.A.Y, e.B.Y)) - YToStripe(Math.Min(e.A.Y, e.B.Y)) + 1;

        if (totalRefs > _edges.Count * 8L)
        {
            _edges.Clear();
            return;
        }

        for (int s = 0; s < stripeCount; s++) _stripes[s] = [];

        for (int i = 0; i < _edges.Count; i++)
        {
            StripeEdge e = _edges[i];
            int sMax = YToStripe(Math.Max(e.A.Y, e.B.Y));

            for (int s = YToStripe(Math.Min(e.A.Y, e.B.Y)); s <= sMax; s++) _stripes[s].Add(i);
        }
    }

    private static List<StripeEdge> EdgesOf(OutPt? op)
    {
        var edges = new List<StripeEdge>();

        if (op is null || op.Next == op || op.Prev == op.Next) return edges;

        OutPt cur = op;

        do
        {
            if (cur.Pt != cur.Next.Pt) edges.Add(new StripeEdge(cur.Pt, cur.Next.Pt));

            cur = cur.Next;
        } while (cur != op);

        return edges;
    }

    private static List<StripeEdge> EdgesOf(Path64 path)
    {
        var edges = new List<StripeEdge>();

        if (path.Count < 3) return edges;

        Point64 prev = path[^1];

        foreach (Point64 pt in path)
        {
            if (pt != prev) edges.Add(new StripeEdge(prev, pt));

            prev = pt;
        }

        return edges;
    }

    /// <summary>Whether the ring doesn't suit an index. The caller then has to test it edge by edge.</summary>
    public bool IsEmpty => _edges.Count == 0;

    public PointInPolygonResult PointInPolygon(Point64 pt)
    {
        if (IsEmpty) return PointInPolygonResult.IsOutside;

        bool inside = false;

        foreach (int idx in _stripes[YToStripe(pt.Y)])
        {
            (Point64 a, Point64 b) = _edges[idx];

            // Skip edges that cannot meet the rightward ray.
            if ((a.Y < pt.Y && b.Y < pt.Y) || (a.Y > pt.Y && b.Y > pt.Y) || (a.X < pt.X && b.X < pt.X)) continue;

            int cross = Geometry.CrossProductSign(a, b, pt);

            // The skip above already bounds pt.Y and the upper x, so on-segment needs only the lower x.
            if (cross == 0 && pt.X >= Math.Min(a.X, b.X)) return PointInPolygonResult.IsOn;

            // Half-open crossing so horizontal edges never affect parity (IsOn only).
            if (a.Y > pt.Y != b.Y > pt.Y && (b.Y > pt.Y ? cross > 0 : cross < 0)) inside = !inside;
        }

        return inside ? PointInPolygonResult.IsInside : PointInPolygonResult.IsOutside;
    }

    private int YToStripe(long y) => (int)Math.Clamp((y - _yMin) / _stripeHeight, 0, _stripes.Length - 1);
}
