using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <summary>Triangles that cover the convex hull of some points, and can be rearranged by swapping diagonals.</summary>
/// <remarks>
/// <para>The mesh consists of half-edges. Half-edge h starts at <c>Origin(h)</c> and ends where its other half, <c>h ^ 1</c>,
/// starts. <c>Next(h)</c> goes on around the face to its left, counter-clockwise for triangles. What lies outside the hull
/// counts as a face too. An edge keeps its number, <c>h >> 1</c>, when others around it change.</para>
/// <para>Which side of a line a point lies on is always decided exactly, so the triangles never overlap, whatever the
/// rounding in the test for Delaunay triangles does.</para>
/// </remarks>
internal sealed class TriangleMesh
{
    // Shewchuk's bound for the rounding in the test below, (10 + 96 e) e with e = 2^-53, rounded up
    private const double InCircleError = 1.2e-15;

    private readonly Point64[] _points;
    private readonly int[] _origin;
    private readonly int[] _next;
    private readonly int[] _previousOuter;
    private readonly bool[] _isOuter;
    private readonly bool[] _isFixed;
    private readonly int[] _outgoing;
    private readonly Stack<int> _suspects = new();
    private readonly Stack<int> _open = new();
    private readonly long _maxSwaps;
    private long _swapsLeft;

    /// <param name="points">The points, each only once, in order of X and then Y.</param>
    public TriangleMesh(Point64[] points)
    {
        // n points have at most 3n - 3 edges
        int halfEdges = 6 * points.Length;
        _points = points;
        _origin = new int[halfEdges];
        _next = new int[halfEdges];
        _previousOuter = new int[halfEdges];
        _isOuter = new bool[halfEdges];
        _isFixed = new bool[halfEdges / 2];
        _outgoing = new int[points.Length];
        _maxSwaps = _swapsLeft = 10_000 + (100L * points.Length);
    }

    public int HalfEdgeCount { get; private set; }

    /// <summary>The number of swaps made, for the tests.</summary>
    public long Swaps => _maxSwaps - _swapsLeft;

    public int Origin(int h) => _origin[h];

    public int End(int h) => _origin[h ^ 1];

    public int Next(int h) => _next[h];

    /// <summary>The corner of h's triangle that's across from it.</summary>
    public int Apex(int h) => _origin[_next[_next[h]]];

    public bool IsOuter(int h) => _isOuter[h];

    /// <summary>A half-edge that starts at a point. <see cref="Turn"/> leads to the others.</summary>
    public int Outgoing(int point) => _outgoing[point];

    /// <summary>The next half-edge that starts at the same point, clockwise.</summary>
    public int Turn(int h) => _next[h ^ 1];

    public bool IsFixed(int h) => _isFixed[h >> 1];

    /// <summary>Whether an edge has to stay, or may be swapped.</summary>
    public void SetFixed(int h, bool isFixed) => _isFixed[h >> 1] = isFixed;

    /// <summary>Connects the points.</summary>
    /// <returns>Whether there are any triangles. Points on one line have none.</returns>
    public bool Build()
    {
        if (_points.Length < 3) return false;

        Connect(0, _points.Length);
        return HalfEdgeCount > 2 * (_points.Length - 1);
    }

    /// <summary>Puts an edge in place of those that cross it.</summary>
    /// <param name="crossed">A half-edge of each edge that's in the way.</param>
    /// <param name="left">The half-edges around the triangles that they separate, on the left of the new edge,
    /// counter-clockwise. The first starts at the end of the new edge, and the last ends at its start.</param>
    /// <param name="right">Those on the right, from the start of the new edge to its end.</param>
    /// <returns>A half-edge of the new edge.</returns>
    public int Replace(List<int> crossed, List<int> left, List<int> right)
    {
        int used = 0, edge = Fill(left, -1);
        Fill(right, edge);
        return edge;

        // Cuts off every corner that points outward as soon as it's complete. Each point here could be seen from the new
        // edge, along one of those that crossed it, so there's never another point in the triangle.
        int Fill(List<int> outline, int last)
        {
            _open.Clear();

            for (int i = 0; i < outline.Count; i++)
            {
                int h = outline[i];
                _outgoing[_origin[h]] = h;

                while (_open.TryPeek(out int before) && GetSide(before, End(h)) > 0)
                {
                    _open.Pop();
                    int closing = last;

                    if (last < 0 || _open.Count > 0 || i < outline.Count - 1)
                    {
                        closing = crossed[used++];
                        _origin[closing] = End(h);
                        _origin[closing ^ 1] = _origin[before];
                    }

                    SetTriangle(before, h, closing);
                    h = closing ^ 1;
                }

                _open.Push(h);
            }

            return _open.Peek();
        }
    }

    /// <summary>Makes Delaunay triangles, as far as the fixed edges allow.</summary>
    public void Improve()
    {
        for (int h = 0; h < HalfEdgeCount; h += 2) _suspects.Push(h);

        SwapIllegal();
    }

    /// <summary>Swaps the marked edges, and those this affects, until every triangle's circle is free of the corners of its
    /// neighbours. That avoids thin triangles.</summary>
    /// <remarks>An edge is swapped only if rounding can't have led to it. Each swap then gets closer to the end, so this
    /// can't go round in circles. The limit on their number keeps rare bad input quick, and only costs quality.</remarks>
    private void SwapIllegal()
    {
        while (_suspects.TryPop(out int h))
        {
            int t = h ^ 1;

            if (_isFixed[h >> 1] || _isOuter[h] || _isOuter[t]) continue;

            Point64 a = _points[_origin[h]], b = _points[_origin[t]], c = _points[Apex(h)], d = _points[Apex(t)];

            // most edges fail the quick test, and the exact one is only there in case its rounding goes wrong
            if (!IsInCircle(a, b, c, d) || !IsConvex(a, b, c, d)) continue;

            if (--_swapsLeft < 0)
            {
                _suspects.Clear();
                return;
            }

            Swap(h);
            _suspects.Push(_next[h]);
            _suspects.Push(_next[_next[h]]);
            _suspects.Push(_next[h ^ 1]);
            _suspects.Push(_next[_next[h ^ 1]]);
        }
    }

    /// <summary>Whether triangles abc and bad form a quadrilateral that its other diagonal, from c to d, also cuts in
    /// two.</summary>
    private static bool IsConvex(Point64 a, Point64 b, Point64 c, Point64 d) =>
        Geometry.CrossProductSign(c, a, d) > 0 && Geometry.CrossProductSign(d, b, c) > 0;

    // replaces an edge by the other diagonal of the triangles beside it
    private void Swap(int h)
    {
        int t = h ^ 1, h1 = _next[h], h2 = _next[h1], t1 = _next[t], t2 = _next[t1];
        int a = _origin[h], b = _origin[t];

        if (_outgoing[a] == h) _outgoing[a] = t1;
        if (_outgoing[b] == t) _outgoing[b] = h1;

        _origin[h] = _origin[t2];
        _origin[t] = _origin[h2];
        SetTriangle(h, h2, t1);
        SetTriangle(t, t2, h1);
    }

    /// <summary>Connects neighbouring points in the order, halves first.</summary>
    /// <returns>The outer half-edges that start at the first and at the last point.</returns>
    private (int First, int Last) Connect(int start, int count)
    {
        if (count == 2)
        {
            int edge = AddEdge(start, start + 1);
            SetOuterNext(edge, edge ^ 1);
            SetOuterNext(edge ^ 1, edge);
            return (edge, edge ^ 1);
        }

        if (count == 3) return ConnectThree(start);

        int half = count / 2;
        (int First, int Last) left = Connect(start, half), right = Connect(start + half, count - half);
        return Join(left, right);
    }

    private (int First, int Last) ConnectThree(int a)
    {
        int ab = AddEdge(a, a + 1), bc = AddEdge(a + 1, a + 2), side = GetSide(ab, a + 2);

        if (side == 0)
        {
            SetOuterNext(ab, bc);
            SetOuterNext(bc, bc ^ 1);
            SetOuterNext(bc ^ 1, ab ^ 1);
            SetOuterNext(ab ^ 1, ab);
            return (ab, bc ^ 1);
        }

        int ca = AddEdge(a + 2, a), inner = side > 0 ? 0 : 1;
        _isOuter[ab ^ inner] = _isOuter[bc ^ inner] = _isOuter[ca ^ inner] = false;

        if (side > 0)
        {
            SetTriangle(ab, bc, ca);
            SetOuterNext(ab ^ 1, ca ^ 1);
            SetOuterNext(ca ^ 1, bc ^ 1);
            SetOuterNext(bc ^ 1, ab ^ 1);
            return (ca ^ 1, bc ^ 1);
        }

        SetTriangle(ab ^ 1, ca ^ 1, bc ^ 1);
        SetOuterNext(ab, bc);
        SetOuterNext(bc, ca);
        SetOuterNext(ca, ab);
        return (ab, ca);
    }

    /// <summary>Fills the gap between two hulls, from the bottom up. All points of one come before those of the
    /// other.</summary>
    private (int First, int Last) Join((int First, int Last) left, (int First, int Last) right)
    {
        int firstPoint = _origin[left.First], lastPoint = _origin[right.Last];

        // outer half-edges go clockwise: down from the last point of the left hull, and up from the first one of the right
        int leftCount = 0, rightCount = 0;
        (int leaving, int arriving) = FindBottom(left.Last, _previousOuter[right.First], ref leftCount, ref rightCount);
        (int leftEnd, int rightEnd) = FindTop(_previousOuter[left.Last], right.First, ref leftCount, ref rightCount);
        int bottom = AddEdge(_origin[leaving], End(arriving)), top = bottom;
        int leftSide = _previousOuter[leaving], rightSide = _next[arriving];

        while (leftCount > 0 || rightCount > 0)
        {
            int added;

            if (IsRightNext(top, leftCount > 0 ? _origin[leftSide] : -1, rightCount > 0 ? End(rightSide) : -1))
            {
                rightCount--;
                added = AddEdge(End(rightSide), _origin[top]);
                int following = _next[rightSide];
                SetTriangle(top, rightSide, added);
                _isOuter[rightSide] = false;
                _suspects.Push(rightSide);
                rightSide = following;
            }
            else
            {
                leftCount--;
                added = AddEdge(End(top), _origin[leftSide]);
                int following = _previousOuter[leftSide];
                SetTriangle(top, added, leftSide);
                _isOuter[leftSide] = false;
                _suspects.Push(leftSide);
                leftSide = following;
            }

            _isOuter[top] = _isOuter[added] = false;
            _suspects.Push(added);
            top = added ^ 1;

            // Done here while there's little to undo. Waiting until the gap is full can give one point so many edges that it
            // gets very slow.
            SwapIllegal();
        }

        // nothing is left of the outside of a hull without triangles if both its sides were filled
        int below = bottom ^ 1;
        SetOuterNext(_isOuter[arriving] ? arriving : top, below);
        SetOuterNext(below, _isOuter[leaving] ? leaving : top);

        if (_isOuter[leftEnd]) SetOuterNext(leftEnd, top);
        if (_isOuter[rightEnd]) SetOuterNext(top, rightEnd);

        return (_origin[top] == firstPoint ? top : left.First, _origin[below] == lastPoint ? below : right.Last);
    }

    // The half-edge that leaves the left hull, and the one that arrives at the right hull, where a line touches both from
    // below. Adds how many edges were passed.
    private (int Leaving, int Arriving) FindBottom(int leaving, int arriving, ref int leftCount, ref int rightCount)
    {
        while (true)
        {
            Point64 a = _points[_origin[leaving]], b = _points[End(arriving)];

            if (Geometry.CrossProductSign(a, b, _points[End(leaving)]) < 0)
            {
                leaving = _next[leaving];
                leftCount++;
            }
            else if (Geometry.CrossProductSign(a, b, _points[_origin[arriving]]) < 0)
            {
                arriving = _previousOuter[arriving];
                rightCount++;
            }
            else
            {
                return (leaving, arriving);
            }
        }
    }

    // the same from above, where the one on the left arrives and the one on the right leaves
    private (int Arriving, int Leaving) FindTop(int arriving, int leaving, ref int leftCount, ref int rightCount)
    {
        while (true)
        {
            Point64 a = _points[End(arriving)], b = _points[_origin[leaving]];

            if (Geometry.CrossProductSign(a, b, _points[_origin[arriving]]) > 0)
            {
                arriving = _previousOuter[arriving];
                leftCount++;
            }
            else if (Geometry.CrossProductSign(a, b, _points[End(leaving)]) > 0)
            {
                leaving = _next[leaving];
                rightCount++;
            }
            else
            {
                return (arriving, leaving);
            }
        }
    }

    // whether the triangle above an edge between the hulls goes up to the next point on the right, rather than the left
    private bool IsRightNext(int top, int left, int right)
    {
        if (right < 0 || GetSide(top, right) <= 0) return false;
        if (left < 0 || GetSide(top, left) <= 0) return true;

        Point64 a = _points[_origin[top]], b = _points[End(top)], l = _points[left], r = _points[right];

        // The right one can be in the way of the left one. That has to be decided exactly. If it's the other way round, the
        // right one isn't in the circle.
        return Geometry.CrossProductSign(b, l, r) >= 0 || IsInCircle(a, b, l, r);
    }

    // on which side of a half-edge a point lies: positive to the left
    private int GetSide(int h, int point) =>
        Geometry.CrossProductSign(_points[_origin[h]], _points[_origin[h ^ 1]], _points[point]);

    private int AddEdge(int from, int to)
    {
        int h = HalfEdgeCount;
        HalfEdgeCount += 2;
        _origin[h] = from;
        _origin[h + 1] = to;
        _outgoing[from] = h;
        _outgoing[to] = h + 1;
        _isOuter[h] = _isOuter[h + 1] = true;
        return h;
    }

    private void SetTriangle(int a, int b, int c)
    {
        _next[a] = b;
        _next[b] = c;
        _next[c] = a;
    }

    private void SetOuterNext(int h, int next)
    {
        _next[h] = next;
        _previousOuter[next] = h;
    }

    /// <summary>Whether d lies inside the circle through a, b and c, which turn counter-clockwise. If that's too close to
    /// tell, it doesn't.</summary>
    private static bool IsInCircle(Point64 a, Point64 b, Point64 c, Point64 d)
    {
        double ax = a.X - d.X, ay = a.Y - d.Y, bx = b.X - d.X, by = b.Y - d.Y, cx = c.X - d.X, cy = c.Y - d.Y;
        double a2 = (ax * ax) + (ay * ay), b2 = (bx * bx) + (by * by), c2 = (cx * cx) + (cy * cy);
        double bc = bx * cy, cb = cx * by, ca = cx * ay, ac = ax * cy, ab = ax * by, ba = bx * ay;
        double determinant = (a2 * (bc - cb)) + (b2 * (ca - ac)) + (c2 * (ab - ba));
        double size = (a2 * (Math.Abs(bc) + Math.Abs(cb))) + (b2 * (Math.Abs(ca) + Math.Abs(ac))) +
            (c2 * (Math.Abs(ab) + Math.Abs(ba)));
        return determinant > InCircleError * size;
    }
}
