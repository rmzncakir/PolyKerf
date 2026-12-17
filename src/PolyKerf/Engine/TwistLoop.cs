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
using System.Numerics;

namespace PolyKerf;

/// <summary>A small triangular loop left by rounding, with the tests that show whether it's a real region.</summary>
internal sealed class TwistLoop
{
    /// <summary>A point nearer than this to an input edge may lie on either side of the rounded output's boundary.</summary>
    public const double NearDist = 0.7;

    /// <summary>The work of <see cref="GetPieces"/> grows with the cube of the number of cuts. Random input seldom has more
    /// than ten.</summary>
    public const int MaxCuts = 50;

    // Past 2^40 across, a loop also has to be this wide to be judged. A long narrow one lies mostly within NearDist of
    // its sides, where the answer at Q says little, and keeping it was more often wrong than right.
    private const double MinFarWidth = 1 << 20;

    private readonly Point64[] _corners;
    private readonly int _orient;
    private readonly long _left, _right, _top, _bottom;

    // Relative to the first corner, doubles below this place the cuts of GetPieces to within a thousandth of a unit, or
    // of the loop's width if it's wider. A piece narrower than that can count to the wrong side.
    private readonly long _localLimit;

    public TwistLoop(OutPt op)
    {
        _corners = [op.Pt, op.Next.Pt, op.Next.Next.Pt];

        foreach (Point64 c in _corners)
            if (!IsInRange(c)) return;

        // the width is twice the area over the longest side
        Int128 twiceArea = ((Int128)(_corners[1].X - _corners[0].X) * (_corners[2].Y - _corners[0].Y)) -
            ((Int128)(_corners[1].Y - _corners[0].Y) * (_corners[2].X - _corners[0].X));
        double longest = Math.Sqrt(Math.Max(Math.Max(Geometry.DistanceSqr(_corners[0], _corners[1]),
            Geometry.DistanceSqr(_corners[1], _corners[2])), Geometry.DistanceSqr(_corners[2], _corners[0])));
        double width = longest > 0 ? Math.Abs((double)twiceArea) / longest : 0;

        if (width < MinFarWidth && !(IsWithin(_corners[1], 1L << 40) && IsWithin(_corners[2], 1L << 40))) return;

        IsUsable = true;
        _orient = Geometry.CrossProductSign(_corners[0], _corners[1], _corners[2]);
        double limit = Math.Max(1, width) * (1L << 40);
        _localLimit = limit < 1L << 62 ? (long)limit : long.MaxValue;
        IsSmall = IsLocal(_corners[1]) && IsLocal(_corners[2]);

        // the loop's centroid, rounded to half units
        Point64 ip = _corners[0];
        Q = new Point64(
            2 * ip.X + HalfUnits(_corners[1].X - ip.X + _corners[2].X - ip.X),
            2 * ip.Y + HalfUnits(_corners[1].Y - ip.Y + _corners[2].Y - ip.Y));

        // edges outside these bounds can't come within NearDist of the loop
        _left = Math.Min(Math.Min(_corners[0].X, _corners[1].X), _corners[2].X) - 1;
        _right = Math.Max(Math.Max(_corners[0].X, _corners[1].X), _corners[2].X) + 1;
        _top = Math.Min(Math.Min(_corners[0].Y, _corners[1].Y), _corners[2].Y) - 1;
        _bottom = Math.Max(Math.Max(_corners[0].Y, _corners[1].Y), _corners[2].Y) + 1;
    }

    /// <summary>False when a corner is out of range, or the loop is long and narrow.</summary>
    public bool IsUsable { get; }

    /// <summary>Whether the loop is small enough for <see cref="GetPieces"/>.</summary>
    public bool IsSmall { get; }

    /// <summary>A point inside the loop, in half units.</summary>
    public Point64 Q { get; }

    /// <summary>Whether a point is near enough for <see cref="GetPieces"/>.</summary>
    public bool IsLocal(Point64 pt) => IsWithin(pt, _localLimit);

    private bool IsWithin(Point64 pt, long limit) =>
        Math.Abs(pt.X - _corners[0].X) < limit && Math.Abs(pt.Y - _corners[0].Y) < limit;

    /// <summary>Whether the triangle has room for a point NearDist from each of its sides. Only for a triangle with two
    /// corners at most a unit apart.</summary>
    public bool HasRoom()
    {
        // from the close pair, whose differences are at most 1, the doubled area is exact
        int k = IsClose(0, 1) ? 0 : IsClose(1, 2) ? 1 : 2;
        Point64 a = _corners[k], b = _corners[(k + 1) % 3], c = _corners[(k + 2) % 3];
        long twiceArea = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        double perimeter = Math.Sqrt(Geometry.DistanceSqr(a, b)) + Math.Sqrt(Geometry.DistanceSqr(b, c)) +
            Math.Sqrt(Geometry.DistanceSqr(c, a));
        return Math.Abs(twiceArea) >= NearDist * perimeter;
    }

    /// <summary>Adds the loop's own winding around Q. Returns false when Q is on the loop.</summary>
    public bool AddOwnWinding(ref int wind)
    {
        for (int i = 0; i < 3; i++)
            if (!AddEdgeWinding(_corners[i], _corners[(i + 1) % 3], ref wind)) return false;

        return true;
    }

    /// <summary>Adds the winding of edge a->b around Q. Returns false when Q is on the edge, or when an end is out of
    /// range and the doubled coordinates could overflow.</summary>
    public bool AddEdgeWinding(Point64 a, Point64 b, ref int wind)
    {
        if (!IsInRange(a) || !IsInRange(b)) return false;

        Point64 a2 = Doubled(a), b2 = Doubled(b), q = Q;

        if (a2.Y <= q.Y == b2.Y <= q.Y)
            return !(a2.Y == q.Y && (a2.X == q.X || (b2.Y == q.Y && a2.X < q.X != b2.X < q.X)));

        int side = Geometry.CrossProductSign(a2, b2, q);

        if (side == 0) return false;
        if (b2.Y > a2.Y == side > 0) wind += side;

        return true;
    }

    /// <summary>Whether a segment may come within NearDist of the loop.</summary>
    public bool IsInReach(Point64 a, Point64 b) =>
        Math.Max(a.X, b.X) >= _left && Math.Min(a.X, b.X) <= _right &&
        Math.Max(a.Y, b.Y) >= _top && Math.Min(a.Y, b.Y) <= _bottom;

    /// <summary>Whether a segment meets the loop's interior or runs along part of one of its sides, by exact separating
    /// axes.</summary>
    public bool IsEnteredBy(Point64 a, Point64 b)
    {
        if (a == b) return false;

        bool alongSide = false;
        bool below = false, above = false;

        for (int i = 0; i < 3; i++)
        {
            int sideA = Geometry.CrossProductSign(_corners[i], _corners[(i + 1) % 3], a);
            int sideB = Geometry.CrossProductSign(_corners[i], _corners[(i + 1) % 3], b);

            if (sideA == 0 && sideB == 0) alongSide = true;
            else if (sideA != _orient && sideB != _orient) return false;

            int side = Geometry.CrossProductSign(a, b, _corners[i]);
            below |= side < 0;
            above |= side > 0;
        }

        return alongSide || (below && above);
    }

    /// <summary>Whether what u-v cuts off the loop, as seen from Q, lies within NearDist of the input edge s0-s1.</summary>
    /// <remarks>The part of the loop beyond u-v is its corners there and a chord that u-v spans when neither end is
    /// inside the loop, so it's all near s0-s1 when they are.</remarks>
    public bool CutIsNear(Point64 u, Point64 v, Point64 s0, Point64 s1)
    {
        if (IsStrictlyInside(u) || IsStrictlyInside(v) || !IsNear(u, s0, s1) || !IsNear(v, s0, s1)) return false;

        int qSide = Geometry.CrossProductSign(Doubled(u), Doubled(v), Q);

        foreach (Point64 c in _corners)
            if (Geometry.CrossProductSign(u, v, c) * qSide <= 0 && !IsNear(c, s0, s1)) return false;

        return true;
    }

    /// <summary>What the winding belongs to that changes across a cut: the subjects, the clips, or the rest of the loop's
    /// ring.</summary>
    public enum CutKind
    {
        Subject,
        Clip,
        Ring,
    }

    /// <summary>An edge that enters the loop.</summary>
    public readonly record struct Cut(Point64 A, Point64 B, CutKind Kind);

    /// <summary>A part of the loop that no cut goes through, and how much the windings there differ from those at Q.</summary>
    public readonly record struct Piece(double Area, int SubjChange, int ClipChange, int RingChange);

    /// <summary>Cuts the loop into pieces. All ends of the cuts have to be local.</summary>
    public List<Piece> GetPieces(List<Cut> cuts)
    {
        List<List<PointD>> shapes = [[ToLocal(_corners[0]), ToLocal(_corners[1]), ToLocal(_corners[2])]];

        // Cutting along the whole line, even if the edge ends inside the loop, gives convex pieces.
        foreach (Cut cut in cuts)
        {
            var next = new List<List<PointD>>();

            foreach (List<PointD> shape in shapes) CutShape(shape, ToLocal(cut.A), ToLocal(cut.B), next);

            shapes = next;
        }

        var pieces = new List<Piece>(shapes.Count);

        foreach (List<PointD> shape in shapes) pieces.Add(GetPiece(shape, cuts));

        return pieces;
    }

    private static void CutShape(List<PointD> shape, PointD a, PointD b, List<List<PointD>> result)
    {
        var left = new List<PointD>();
        var right = new List<PointD>();

        for (int i = 0; i < shape.Count; i++)
        {
            PointD p = shape[i], q = shape[(i + 1) % shape.Count];
            double sideP = Cross(a, b, p), sideQ = Cross(a, b, q);

            if (sideP >= 0) left.Add(p);
            if (sideP <= 0) right.Add(p);
            if (sideP > 0 == sideQ > 0 || sideP == 0 || sideQ == 0) continue;

            double t = sideP / (sideP - sideQ);
            var pt = new PointD(p.x + (t * (q.x - p.x)), p.y + (t * (q.y - p.y)));
            left.Add(pt);
            right.Add(pt);
        }

        if (left.Count > 2) result.Add(left);
        if (right.Count > 2) result.Add(right);
    }

    // The way from Q to the piece's middle stays inside the loop, so only edges that enter the loop can cross it. Rounding
    // matters only for pieces that are too thin to count.
    private Piece GetPiece(List<PointD> shape, List<Cut> cuts)
    {
        double twiceArea = 0, x = 0, y = 0;

        for (int i = 0; i < shape.Count; i++)
        {
            x += shape[i].x;
            y += shape[i].y;

            if (i > 1) twiceArea += Cross(shape[0], shape[i - 1], shape[i]);
        }

        var middle = new PointD(x / shape.Count, y / shape.Count);
        var q = new PointD((Q.X - (2 * _corners[0].X)) / 2.0, (Q.Y - (2 * _corners[0].Y)) / 2.0);
        Span<int> changes = [0, 0, 0];

        foreach (Cut cut in cuts)
        {
            PointD a = ToLocal(cut.A), b = ToLocal(cut.B);
            int side = Geometry.CrossProductSign(Doubled(cut.A), Doubled(cut.B), Q);

            if (Cross(a, b, middle) * side < 0 && Cross(q, middle, a) > 0 != Cross(q, middle, b) > 0)
                changes[(int)cut.Kind] -= side;
        }

        return new Piece(Math.Abs(twiceArea) / 2, changes[(int)CutKind.Subject], changes[(int)CutKind.Clip],
            changes[(int)CutKind.Ring]);
    }

    private PointD ToLocal(Point64 pt) => new(pt.X - _corners[0].X, pt.Y - _corners[0].Y);

    // twice the area of a triangle, positive if c is to the left of the line from a to b
    private static double Cross(PointD a, PointD b, PointD c) =>
        ((b.x - a.x) * (c.y - a.y)) - ((b.y - a.y) * (c.x - a.x));

    /// <summary>Whether a point lies inside the loop and at least NearDist from its sides.</summary>
    public bool IsDeep(Point64 pt)
    {
        if (pt.X <= _left || pt.X >= _right || pt.Y <= _top || pt.Y >= _bottom || !IsStrictlyInside(pt)) return false;

        for (int i = 0; i < 3; i++)
            if (IsNearLine(pt, _corners[i], _corners[(i + 1) % 3])) return false;

        return true;
    }

    private bool IsClose(int i, int j) =>
        Math.Abs(_corners[i].X - _corners[j].X) < 2 && Math.Abs(_corners[i].Y - _corners[j].Y) < 2;

    private bool IsStrictlyInside(Point64 pt) =>
        Geometry.CrossProductSign(_corners[0], _corners[1], pt) == _orient &&
        Geometry.CrossProductSign(_corners[1], _corners[2], pt) == _orient &&
        Geometry.CrossProductSign(_corners[2], _corners[0], pt) == _orient;

    // Whether pt is within NearDist of the segment. A point that near an end is that end, since both are whole
    // units, so otherwise it has to be beside the segment.
    private static bool IsNear(Point64 pt, Point64 s0, Point64 s1)
    {
        if (pt == s0 || pt == s1) return true;
        if (s0 == s1) return false;

        Int128 dx = s1.X - s0.X, dy = s1.Y - s0.Y;
        Int128 dot = (dx * (pt.X - s0.X)) + (dy * (pt.Y - s0.Y));
        return dot > 0 && dot < (dx * dx) + (dy * dy) && IsNearLine(pt, s0, s1);
    }

    // Whether pt is within NearDist, 0.7, of the line through a and b: 10 |cross| < 7 |b - a|, squared and exact. As
    // with PerpendicDistFromLineSqrd, every point is near a line through one point.
    private static bool IsNearLine(Point64 pt, Point64 a, Point64 b)
    {
        if (a == b) return true;

        Int128 dx = b.X - a.X, dy = b.Y - a.Y;
        BigInteger cross = (dx * (pt.Y - a.Y)) - (dy * (pt.X - a.X));
        return 100 * cross * cross < 49 * (BigInteger)((dx * dx) + (dy * dy));
    }

    private static Point64 Doubled(Point64 pt) => new(2 * pt.X, 2 * pt.Y);

    // 2 sum / 3 to the nearest whole number, which is never a tie
    private static long HalfUnits(long sum) => (long)(((2 * (Int128)sum) + Int128.Sign(sum)) / 3);

    private static bool IsInRange(Point64 pt) =>
        pt.X is >= -Geometry.MaxCoord and <= Geometry.MaxCoord && pt.Y is >= -Geometry.MaxCoord and <= Geometry.MaxCoord;
}
