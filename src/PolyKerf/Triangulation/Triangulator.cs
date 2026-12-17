/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.triangulation.cpp, Clipper2 C++ 2.0 (commit 4be46556)   *
*******************************************************************************/

using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <summary>Cuts polygons into triangles, with a sweep from the largest Y to the smallest.</summary>
/// <remarks>Edges that belong to the polygons are fixed, those between two triangles are loose. An instance is used
/// once.</remarks>
internal sealed partial class Triangulator(bool useDelaunay)
{
    private readonly List<Edge> _edges = [];
    private readonly List<Corner> _corners = [];
    private readonly List<Triangle> _triangles = [];
    private readonly Stack<Edge> _horizontals = new();
    private readonly Stack<Corner> _localMinima = new();
    private readonly Stack<Edge> _pending = new();
    private Edge? _firstActive;
    private Corner? _lowermost;
    private long _stepsLeft;

    /// <summary>Why the triangulation failed, for the tests.</summary>
    internal string? Failure { get; private set; }

    /// <summary>The number of steps taken, for the tests.</summary>
    internal long Steps { get; private set; }

    /// <param name="paths">The polygons.</param>
    /// <param name="solution">Receives the triangles.</param>
    public TriangulateResult Execute(Paths64 paths, Paths64 solution)
    {
        long points = 0;

        foreach (Path64 path in paths) points += path.Count;

        long maxSteps = 10_000 + (1_000 * points);
        _stepsLeft = maxSteps;

        try
        {
            return Run(paths, solution);
        }
        catch (TriangulationException e)
        {
            Failure = e.Message;
            return TriangulateResult.Fail;
        }
        finally
        {
            Steps = maxSteps - _stepsLeft;
        }
    }

    private TriangulateResult Run(Paths64 paths, Paths64 solution)
    {
        foreach (Path64 path in paths) AddPath(path);

        if (_corners.Count < 3) return TriangulateResult.NoPolygons;

        FixOrientation();
        StableSort.Sort(_edges, default(LeftToRight));

        if (!FixupEdgeIntersects()) return TriangulateResult.PathsIntersect;

        StableSort.Sort(_corners, default(BottomToTop));
        MergeDupOrCollinearCorners();
        Sweep();

        if (useDelaunay)
        {
            while (_pending.TryPop(out Edge? edge)) ForceLegal(edge);
        }

        foreach (Triangle triangle in _triangles)
        {
            Path64 path = ToPath(triangle);
            int turn = Geometry.CrossProductSign(path[0], path[1], path[2]);

            if (turn == 0) continue;
            if (turn < 0) path.Reverse();

            solution.Add(path);
        }

        return TriangulateResult.Success;
    }

    private void Sweep()
    {
        long currY = _corners[0].Pt.Y;

        foreach (Corner corner in _corners)
        {
            if (corner.Edges.Count == 0) continue;

            if (corner.Pt.Y != currY)
            {
                while (_localMinima.TryPop(out Corner? localMinimum)) JoinInnerLocalMinimum(localMinimum, currY);

                while (_horizontals.TryPop(out Edge? edge))
                {
                    if (edge.IsCompleted) continue;

                    if (edge.Bottom == edge.Left)
                    {
                        if (edge.IsLeftBound) TriangulateLeft(edge, edge.Bottom, currY);
                    }
                    else if (edge.IsRightBound)
                    {
                        TriangulateRight(edge, edge.Bottom, currY);
                    }
                }

                currY = corner.Pt.Y;
            }

            AddEdgesOf(corner);

            if (corner.IsInnerLocalMinimum) _localMinima.Push(corner);
        }

        while (_horizontals.TryPop(out Edge? edge))
        {
            if (!edge.IsCompleted && edge.Bottom == edge.Left) TriangulateLeft(edge, edge.Bottom, currY);
        }
    }

    private void AddEdgesOf(Corner corner)
    {
        // Edges can be added or removed in the loop. Going down is safe, since those added are loose.
        for (int i = corner.Edges.Count - 1; i >= 0; i--)
        {
            if (i >= corner.Edges.Count) continue;

            Edge edge = corner.Edges[i];

            if (edge.IsCompleted || edge.IsLoose) continue;

            if (edge.IsHorizontal) _horizontals.Push(edge);

            if (corner == edge.Bottom)
            {
                // the edges of an inner local minimum wait until it's joined
                if (!corner.IsInnerLocalMinimum) AddToActives(edge);
            }
            else if (!edge.IsHorizontal)
            {
                if (edge.IsLeftBound) TriangulateLeft(edge, edge.Bottom, corner.Pt.Y);
                else TriangulateRight(edge, edge.Bottom, corner.Pt.Y);
            }
        }
    }

    private void JoinInnerLocalMinimum(Corner localMinimum, long currY)
    {
        Edge edge = JoinToCornerBelow(localMinimum) ??
            throw new TriangulationException("nothing is below an inner local minimum");

        if (edge.IsHorizontal)
        {
            if (edge.Left == edge.Bottom) TriangulateLeft(edge, edge.Bottom, currY);
            else TriangulateRight(edge, edge.Bottom, currY);
        }
        else
        {
            TriangulateLeft(edge, edge.Bottom, currY);

            if (!edge.IsCompleted) TriangulateRight(edge, edge.Bottom, currY);
        }

        if (localMinimum.Edges.Count < 2) throw new TriangulationException("an inner local minimum lost its edges");

        AddToActives(localMinimum.Edges[0]);
        AddToActives(localMinimum.Edges[1]);
    }

    private Edge? JoinToCornerBelow(Corner above)
    {
        long xAbove = above.Pt.X, yAbove = above.Pt.Y;
        Edge? below = null;
        double bestDistance = 0;

        // the closest edge with an end that isn't above
        for (Edge? e = _firstActive; e is not null; e = e.Next)
        {
            if (e.Left.Pt.X > xAbove || e.Right.Pt.X < xAbove || e.Bottom.Pt.Y < yAbove || e.Bottom == above ||
                e.Top == above || Geometry.CrossProductSign(e.Left.Pt, above.Pt, e.Right.Pt) < 0)
            {
                continue;
            }

            double distance = DistanceFromSegmentSqr(above.Pt, e.Left.Pt, e.Right.Pt);

            if (below is not null && distance >= bestDistance) continue;

            below = e;
            bestDistance = distance;
        }

        if (below is null) return null;

        Corner best = below.Top.Pt.Y <= yAbove ? below.Bottom : below.Top;
        bool isOnLeft = best.Pt.X < xAbove;

        // where an edge is in the way, take its end instead
        for (Edge? e = _firstActive; e is not null; e = e.Next)
        {
            bool isBetween = isOnLeft
                ? e.Right.Pt.X > best.Pt.X && e.Left.Pt.X < xAbove
                : e.Right.Pt.X < best.Pt.X && e.Left.Pt.X > xAbove;

            if (isBetween && e.Bottom.Pt.Y > yAbove && e.Top.Pt.Y < best.Pt.Y &&
                SegmentsCross(e.Bottom.Pt, e.Top.Pt, best.Pt, above.Pt))
            {
                best = e.Top.Pt.Y > yAbove ? e.Top : e.Bottom;
            }
        }

        return CreateEdge(best, above, EdgeKind.Loose);
    }

    private bool HasHorizontalBetween(Corner a, Corner b)
    {
        long y = a.Pt.Y, left = Math.Min(a.Pt.X, b.Pt.X), right = Math.Max(a.Pt.X, b.Pt.X);

        for (Edge? e = _firstActive; e is not null; e = e.Next)
        {
            if (e.Left.Pt.Y == y && e.Right.Pt.Y == y && e.Left.Pt.X >= left && e.Right.Pt.X <= right &&
                (e.Left.Pt.X != left || e.Left.Pt.X != right))
            {
                return true;
            }
        }

        return false;
    }

    private void TriangulateLeft(Edge edge, Corner pivot, long minY) => Triangulate(edge, pivot, minY, -1);

    private void TriangulateRight(Edge edge, Corner pivot, long minY) => Triangulate(edge, pivot, minY, 1);

    /// <summary>Adds triangles around an edge's end for as long as the next edge there allows it.</summary>
    /// <param name="edge">The edge to start from.</param>
    /// <param name="pivot">One of its ends.</param>
    /// <param name="minY">How far up the sweep has come.</param>
    /// <param name="side">-1 for edges that turn left from this one, 1 for those that turn right.</param>
    private void Triangulate(Edge edge, Corner pivot, long minY, int side)
    {
        while (true)
        {
            Step();
            Corner from = edge.OtherEnd(pivot);
            Corner? to = null;
            Edge? toEdge = null;

            foreach (Edge e in pivot.Edges)
            {
                if (e == edge || !e.IsActive) continue;

                Corner end = e.OtherEnd(pivot);

                if (end == from) continue;

                int turn = side * Geometry.CrossProductSign(from.Pt, pivot.Pt, end.Pt);

                if (turn == 0)
                {
                    // the pivot lies between them
                    if ((from.Pt.X > pivot.Pt.X) == (pivot.Pt.X > end.Pt.X)) continue;
                }
                else if (turn < 0 ||
                    (to is not null && side * Geometry.CrossProductSign(end.Pt, pivot.Pt, to.Pt) <= 0))
                {
                    continue;
                }

                to = end;
                toEdge = e;
            }

            if (to is null || toEdge is null || to.Pt.Y < minY) return;

            // not across a fixed edge
            if (to.Pt.Y != pivot.Pt.Y && toEdge.Kind == (to.Pt.Y < pivot.Pt.Y == side < 0 ? EdgeKind.Ascend : EdgeKind.Descend))
                return;

            Edge? third = FindEdgeBetween(to, from, side < 0 ? to.Pt.Y < from.Pt.Y : to.Pt.Y > from.Pt.Y);

            if (third is null)
            {
                if (to.Pt.Y == from.Pt.Y && from.Pt.Y == minY && HasHorizontalBetween(to, from)) return;

                third = CreateEdge(to, from, EdgeKind.Loose);
            }

            CreateTriangle(edge, side < 0 ? toEdge : third, side < 0 ? third : toEdge);

            if (third.IsCompleted) return;

            edge = third;
            pivot = to;
        }
    }

    // swaps the diagonal of two triangles when the circle through one of them contains the other's far corner
    private void ForceLegal(Edge edge)
    {
        Step();

        if (edge.FirstTriangle is not { } a || edge.SecondTriangle is not { } b) return;

        (Edge? leftA, Edge? rightA, Corner? farA) = GetSurroundings(a, edge);
        (Edge? leftB, Edge? rightB, Corner? farB) = GetSurroundings(b, edge);

        if (farA is null) throw new TriangulationException("a triangle doesn't fit its edge");

        int turn = Geometry.CrossProductSign(farA.Pt, edge.Left.Pt, edge.Right.Pt);

        if (turn == 0) return;
        if (farB is null) throw new TriangulationException("a triangle doesn't fit its edge");

        double inCircle = InCircleTest(farA.Pt, edge.Left.Pt, edge.Right.Pt, farB.Pt);

        if (inCircle == 0 || (turn > 0) == (inCircle < 0)) return;

        // from here on these aren't its left and right ends any more, which nothing needs
        edge.Left = farA;
        edge.Right = farB;
        Rebuild(a, b, edge, leftA, leftB);
        Rebuild(b, a, edge, rightA, rightB);
    }

    // the triangle's other edges at the left and the right end of the edge, and the corner across from it
    private static (Edge? AtLeft, Edge? AtRight, Corner? Far) GetSurroundings(Triangle triangle, Edge edge)
    {
        Edge? atLeft = null, atRight = null;
        Corner? far = null;

        foreach (Edge e in triangle.Edges)
        {
            if (e == edge) continue;

            if (e.Left == edge.Left)
            {
                atLeft = e;
                far = e.Right;
            }
            else if (e.Right == edge.Left)
            {
                atLeft = e;
                far = e.Left;
            }
            else
            {
                atRight = e;
            }
        }

        return (atLeft, atRight, far);
    }

    private void Rebuild(Triangle triangle, Triangle other, Edge edge, Edge? second, Edge? third)
    {
        triangle.Edges[0] = edge;

        for (int i = 1; i < 3; i++)
        {
            Edge e = (i == 1 ? second : third) ?? throw new TriangulationException("a triangle lacks an edge");
            triangle.Edges[i] = e;

            if (e.IsLoose) _pending.Push(e);
            if (e.FirstTriangle == triangle || e.SecondTriangle == triangle) continue;

            if (e.FirstTriangle == other) e.FirstTriangle = triangle;
            else if (e.SecondTriangle == other) e.SecondTriangle = triangle;
            else throw new TriangulationException("an edge doesn't have its triangle");
        }
    }

    private Edge CreateEdge(Corner a, Corner b, EdgeKind kind)
    {
        bool isUpward = a.Pt.Y >= b.Pt.Y, isRightward = a.Pt.X <= b.Pt.X;
        var edge = new Edge
        {
            Bottom = isUpward ? a : b,
            Top = isUpward ? b : a,
            Left = isRightward ? a : b,
            Right = isRightward ? b : a,
            Kind = kind,
        };
        _edges.Add(edge);
        a.Edges.Add(edge);
        b.Edges.Add(edge);

        if (kind == EdgeKind.Loose)
        {
            _pending.Push(edge);
            AddToActives(edge);
        }

        return edge;
    }

    private void CreateTriangle(Edge a, Edge b, Edge c)
    {
        var triangle = new Triangle(a, b, c);
        _triangles.Add(triangle);

        foreach (Edge e in triangle.Edges)
        {
            if (e.FirstTriangle is not null)
            {
                e.SecondTriangle = triangle;
                RemoveFromActives(e);
            }
            else
            {
                e.FirstTriangle = triangle;

                // a loose edge stays until it has a triangle on both sides
                if (!e.IsLoose) RemoveFromActives(e);
            }
        }
    }

    private void AddToActives(Edge edge)
    {
        if (edge.IsActive) return;

        edge.Previous = null;
        edge.Next = _firstActive;
        edge.IsActive = true;

        if (_firstActive is not null) _firstActive.Previous = edge;

        _firstActive = edge;
    }

    private void RemoveFromActives(Edge edge)
    {
        edge.Bottom.Remove(edge);
        edge.Top.Remove(edge);

        if (edge.Next is not null) edge.Next.Previous = edge.Previous;
        if (edge.Previous is not null) edge.Previous.Next = edge.Next;
        if (_firstActive == edge) _firstActive = edge.Next;

        edge.IsActive = false;
    }

    private static Edge? FindEdgeBetween(Corner a, Corner b, bool preferAscending)
    {
        Edge? result = null;

        foreach (Edge e in a.Edges)
        {
            if (e.Left != b && e.Right != b) continue;
            if (e.IsLoose || (e.Kind == EdgeKind.Ascend) == preferAscending) return e;

            result = e;
        }

        return result;
    }

    private static Path64 ToPath(Triangle triangle)
    {
        Edge first = triangle.Edges[0], second = triangle.Edges[1];
        Point64 a = first.Left.Pt, b = first.Right.Pt, c = second.Left.Pt;
        return [a, b, c == a || c == b ? second.Right.Pt : c];
    }

    /// <summary>Counts the passes through every loop that bad input could keep going.</summary>
    private void Step()
    {
        if (--_stepsLeft < 0) throw new TriangulationException("too many steps");
    }

    // the sign depends on which way a, b and c turn, and these must not lie on one line
    private static double InCircleTest(Point64 a, Point64 b, Point64 c, Point64 d)
    {
        double ax = a.X - d.X, ay = a.Y - d.Y, az = Geometry.Sqr(ax) + Geometry.Sqr(ay);
        double bx = b.X - d.X, by = b.Y - d.Y, bz = Geometry.Sqr(bx) + Geometry.Sqr(by);
        double cx = c.X - d.X, cy = c.Y - d.Y, cz = Geometry.Sqr(cx) + Geometry.Sqr(cy);
        return (ax * ((by * cz) - (cy * bz))) - (bx * ((ay * cz) - (cy * az))) + (cx * ((ay * bz) - (by * az)));
    }

    private static double DistanceFromSegmentSqr(Point64 pt, Point64 seg1, Point64 seg2)
    {
        double dx = seg2.X - seg1.X, dy = seg2.Y - seg1.Y, ax = pt.X - seg1.X, ay = pt.Y - seg1.Y;
        double along = (ax * dx) + (ay * dy), lengthSqr = Geometry.Sqr(dx) + Geometry.Sqr(dy);

        if (along < 0) return Geometry.DistanceSqr(pt, seg1);
        if (along > lengthSqr) return Geometry.DistanceSqr(pt, seg2);

        return Geometry.Sqr((ax * dy) - (dx * ay)) / lengthSqr;
    }

    private static bool SegmentsCross(Point64 a1, Point64 a2, Point64 b1, Point64 b2)
    {
        if (a1 == b1 || a2 == b1 || a2 == b2) return false;

        double ady = a2.Y - a1.Y, adx = a2.X - a1.X, bdy = b2.Y - b1.Y, bdx = b2.X - b1.X;
        double cp = (ady * bdx) - (bdy * adx);

        if (cp == 0) return false;

        double x = a1.X - b1.X, y = a1.Y - b1.Y;
        return IsWithin((x * bdy) - (y * bdx), cp) && IsWithin((x * ady) - (y * adx), cp);

        static bool IsWithin(double t, double cp) => t >= 0 ? cp > 0 && t < cp : cp < 0 && t > cp;
    }
}
