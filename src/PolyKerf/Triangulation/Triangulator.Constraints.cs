using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <content>Makes the polygons' edges appear in the mesh.</content>
internal sealed partial class Triangulator
{
    /// <summary>How deep edges may cross and still count as rounded, in units of the last digit that's kept. The result of a
    /// union can have edges that cross each other, since it rounds both the edges and the points beside them.</summary>
    private const double MaxRepair = 2;

    private readonly List<(int From, int To)> _segments = [];
    private readonly List<int> _segmentEdges = []; // where each segment is among the edges of all paths, as the check counts them
    private readonly List<Piece> _pieces = [];
    private readonly Stack<Piece> _waiting = new();
    private readonly List<int> _crossed = [];
    private readonly List<int> _left = [];
    private readonly List<int> _right = [];
    private int[] _firstPiece = [];
    private Int128 _repairedArea; // twice what the repairs added to the polygons
    private (int First, int Second)? _crossing; // two segments that cross, found by the first repair

    /// <summary>A segment, or the part of it between two points it passes through.</summary>
    /// <param name="Segment">The index of the whole segment.</param>
    /// <param name="From">The point it starts at.</param>
    /// <param name="To">The point it ends at.</param>
    /// <param name="Next">The index of the next piece on the same edge of the mesh, or -1.</param>
    private readonly record struct Piece(int Segment, int From, int To, int Next);

    private TriangulateResult AddConstraints()
    {
        _firstPiece = new int[_mesh.HalfEdgeCount / 2];
        Array.Fill(_firstPiece, -1);

        // A segment can have many edges in its way, but that leaves fewer for the others if they don't come one beside the
        // other. Steps of this size spread any number of them evenly.
        int count = _segments.Count, step = GetStep(count);

        for (int i = 0, at = 0; i < count; i++, at = (int)(((long)at + step) % count))
        {
            _waiting.Push(new Piece(at, _segments[at].From, _segments[at].To, -1));

            while (_waiting.TryPop(out Piece piece))
            {
                if (!TryAdd(piece)) return TriangulateResult.PathsIntersect;
                if (_stepsLeft < 0) return TriangulateResult.Fail;
            }
        }

        return TriangulateResult.Success;
    }

    // about 0.618 of the count, and without a common divisor, so that the steps reach everything once
    private static int GetStep(int count)
    {
        int step = Math.Max((int)(count * 0.6180339887498949), 1);

        while (Gcd(step, count) != 1) step++;

        return step;

        static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
    }

    /// <summary>Adds a piece, or splits it and leaves its parts waiting.</summary>
    /// <returns>False if it crosses another one by more than rounding can explain.</returns>
    private bool TryAdd(Piece piece)
    {
        // Looks around both ends at once. One can have very many edges, but then the other seldom does.
        (int h, int goal) = (_mesh.Outgoing(piece.From), piece.To);
        (int other, int otherGoal) = (_mesh.Outgoing(piece.To), piece.From);

        while (true)
        {
            _stepsLeft--;
            int end = _mesh.End(h);

            if (end == goal)
            {
                Fix(h, piece);
                return true;
            }

            Point64 from = _points[_mesh.Origin(h)], to = _points[goal];
            int side = Geometry.CrossProductSign(from, to, _points[end]);

            if (side == 0 && IsAhead(from, to, _points[end]))
            {
                Split(piece, end);
                return true;
            }

            if (side < 0 && !_mesh.IsOuter(h) && Geometry.CrossProductSign(from, to, _points[_mesh.Apex(h)]) > 0)
                return TryAddAcross(piece, h, goal);

            h = _mesh.Turn(h);
            (h, goal, other, otherGoal) = (other, otherGoal, h, goal);
        }
    }

    // h is the half-edge right of the piece at the end it's followed from, and goal the point at its other end
    private bool TryAddAcross(Piece piece, int h, int goal)
    {
        Point64 from = _points[_mesh.Origin(h)], to = _points[goal];
        int crossed = _mesh.Next(h); // from the right to the left
        _crossed.Clear();
        _left.Clear();
        _right.Clear();
        _right.Add(h);
        _left.Add(_mesh.Next(crossed));

        while (true)
        {
            _stepsLeft--;

            if (_mesh.IsFixed(crossed)) return TryRepair(piece, crossed);

            _crossed.Add(crossed);
            int right = _mesh.Next(crossed ^ 1), left = _mesh.Next(right), apex = _mesh.Origin(left);
            int side = apex == goal ? 0 : Geometry.CrossProductSign(from, to, _points[apex]);

            if (side == 0 && apex != goal)
            {
                Split(piece, apex);
                return true;
            }

            if (side >= 0) _left.Add(left);
            if (side <= 0) _right.Add(right);
            if (side == 0) break;

            crossed = side < 0 ? left : right;
        }

        _left.Reverse();
        Fix(_mesh.Replace(_crossed, _left, _right), piece);
        return true;
    }

    /// <summary>Where a piece crosses another one, leads one of them through an end of the other.</summary>
    private bool TryRepair(Piece piece, int crossed)
    {
        double best = MaxRepair;
        int point = -1;
        bool splitsOther = false;

        foreach (int end in (ReadOnlySpan<int>)[_mesh.Origin(crossed), _mesh.End(crossed)])
        {
            if (GetDistance(piece, end) is not { } distance || distance > best || (point >= 0 && distance == best)) continue;

            (best, point) = (distance, end);
        }

        foreach (int end in (ReadOnlySpan<int>)[piece.From, piece.To])
        {
            double? distance = 0;

            for (int i = _firstPiece[crossed >> 1]; i >= 0; i = _pieces[i].Next)
                distance = GetDistance(_pieces[i], end) is { } other && distance is { } largest ? Math.Max(largest, other) : null;

            if (distance is null || distance > best || (point >= 0 && distance == best)) continue;

            (best, point, splitsOther) = (distance.Value, end, true);
        }

        if (point < 0) return false;

        int fixedPiece = _firstPiece[crossed >> 1];

        // Before the first repair every piece lies on its segment, so these two segments of the input cross.
        if (_crossing is null && fixedPiece >= 0) _crossing = (piece.Segment, _pieces[fixedPiece].Segment);

        if (!splitsOther)
        {
            Repair(piece, point);
            return true;
        }

        _waiting.Push(piece);
        int next = _firstPiece[crossed >> 1];
        _firstPiece[crossed >> 1] = -1;
        _mesh.SetFixed(crossed, false);

        for (; next >= 0; next = _pieces[next].Next) Repair(_pieces[next], point);

        return true;
    }

    private void Repair(Piece piece, int point)
    {
        Repairs++;
        _repairedArea += CrossProduct(_points[piece.From], _points[point], _points[piece.To]);
        Split(piece, point);
    }

    /// <summary>How far a point is from the segment a piece belongs to, or null if it isn't between the piece's
    /// ends.</summary>
    /// <remarks>Measuring from the whole segment keeps repeated repairs from adding up. Going only forward along it keeps
    /// them from going on for ever.</remarks>
    private double? GetDistance(Piece piece, int point)
    {
        (int from, int to) = _segments[piece.Segment];
        Point64 a = _points[from], b = _points[to], pt = _points[point];

        if (!IsBefore(a, b, _points[piece.From], pt) || !IsBefore(a, b, pt, _points[piece.To])) return null;

        return Math.Abs((double)CrossProduct(a, b, pt)) / Math.Sqrt(Geometry.DistanceSqr(a, b));
    }

    // whether p comes before q in the direction from a to b
    private static bool IsBefore(Point64 a, Point64 b, Point64 p, Point64 q) =>
        ((Int128)(b.X - a.X) * (q.X - p.X)) + ((Int128)(b.Y - a.Y) * (q.Y - p.Y)) > 0;

    // for a point on the line through both: whether it's on the same side of the first as the second
    private static bool IsAhead(Point64 from, Point64 to, Point64 pt) =>
        from.X != to.X ? pt.X > from.X == to.X > from.X : pt.Y > from.Y == to.Y > from.Y;

    private void Split(Piece piece, int point)
    {
        _waiting.Push(new Piece(piece.Segment, point, piece.To, -1));
        _waiting.Push(new Piece(piece.Segment, piece.From, point, -1));
    }

    private void Fix(int h, Piece piece)
    {
        _mesh.SetFixed(h, true);
        _pieces.Add(piece with { Next = _firstPiece[h >> 1] });
        _firstPiece[h >> 1] = _pieces.Count - 1;
    }

    /// <summary>How many more pieces run along a half-edge than against it.</summary>
    private int GetWeight(int h)
    {
        int weight = 0, from = _mesh.Origin(h);

        for (int i = _firstPiece[h >> 1]; i >= 0; i = _pieces[i].Next) weight += _pieces[i].From == from ? 1 : -1;

        return weight;
    }
}
