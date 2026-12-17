/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.triangulation.cpp, Clipper2 C++ 2.0 (commit 4be46556)   *
*******************************************************************************/

using System;

namespace PolyKerf;

/// <content>Turns the paths into corners and edges, and repairs what rounding left behind.</content>
internal sealed partial class Triangulator
{
    private void AddPath(Path64 path)
    {
        int count = path.Count, start = 0;

        if (!FindLocalMinimum(path, ref start)) return;

        int previous = Previous(start), next = Next(start), i = start;

        // a local minimum can be the tip of a spike, which has no inside
        while (Geometry.IsCollinear(path[previous], path[i], path[next]))
        {
            Step();
            FindLocalMinimum(path, ref i);

            if (i == start) return;

            previous = Previous(i);
            next = Next(i);
        }

        int firstIndex = _corners.Count;
        Corner first = AddCorner(path[i]);
        first.IsInnerLocalMinimum = Geometry.CrossProductSign(path[previous], path[i], path[next]) < 0;
        Corner last = first;
        i = next;

        while (true)
        {
            Step();

            // this is a local minimum
            _localMinima.Push(last);

            if (_lowermost is null || last.Pt.Y > _lowermost.Pt.Y ||
                (last.Pt.Y == _lowermost.Pt.Y && last.Pt.X < _lowermost.Pt.X))
            {
                _lowermost = last;
            }

            next = Next(i);

            if (Geometry.IsCollinear(last.Pt, path[i], path[next]))
            {
                i = next;
                continue;
            }

            while (path[i].Y <= last.Pt.Y)
            {
                Corner corner = AddCorner(path[i]);
                CreateEdge(last, corner, EdgeKind.Ascend);
                last = corner;
                Advance();
            }

            Corner beforeLast = last;

            while (i != start && path[i].Y >= last.Pt.Y)
            {
                Corner corner = AddCorner(path[i]);
                CreateEdge(corner, last, EdgeKind.Descend);
                beforeLast = last;
                last = corner;
                Advance();
            }

            if (i == start) break;

            if (Geometry.CrossProductSign(beforeLast.Pt, last.Pt, path[i]) < 0) last.IsInnerLocalMinimum = true;
        }

        CreateEdge(first, last, EdgeKind.Descend);
        int added = _corners.Count - firstIndex;

        if (added > 3 || (added == 3 && !IsTiny(_corners[^3].Pt, _corners[^2].Pt, _corners[^1].Pt))) return;

        // without edges the corners are ignored
        for (int j = firstIndex; j < _corners.Count; j++) _corners[j].Edges.Clear();

        int Next(int index) => (index + 1) % count;

        // the last point before this one that isn't the same
        int Previous(int index)
        {
            Point64 pt = path[index];

            do index = index == 0 ? count - 1 : index - 1;
            while (path[index] == pt);

            return index;
        }

        // to the next point that isn't on one line with the last corner and the point after it
        void Advance()
        {
            i = next;
            next = Next(i);

            while (Geometry.IsCollinear(last.Pt, path[i], path[next]))
            {
                Step();
                i = next;
                next = Next(i);
            }
        }
    }

    private Corner AddCorner(Point64 pt)
    {
        Step();
        var corner = new Corner(pt);
        _corners.Add(corner);
        return corner;
    }

    private static bool FindLocalMinimum(Path64 path, ref int index)
    {
        int count = path.Count;

        if (count < 3) return false;

        int start = index, next = (index + 1) % count;

        while (path[next].Y <= path[index].Y)
        {
            index = next;
            next = (next + 1) % count;

            if (index == start) return false; // the path is horizontal
        }

        while (path[next].Y >= path[index].Y)
        {
            index = next;
            next = (next + 1) % count;
        }

        return true;
    }

    private static bool IsTiny(Point64 a, Point64 b, Point64 c) =>
        Geometry.DistanceSqr(a, b) <= 1 || Geometry.DistanceSqr(b, c) <= 1 || Geometry.DistanceSqr(c, a) <= 1;

    // the sweep expects outer paths to be clockwise, and holes to be wound the other way
    private void FixOrientation()
    {
        if (_lowermost!.IsInnerLocalMinimum)
        {
            foreach (Corner corner in _localMinima) corner.IsInnerLocalMinimum = !corner.IsInnerLocalMinimum;
            foreach (Edge edge in _edges) edge.Kind = edge.IsLeftBound ? EdgeKind.Descend : EdgeKind.Ascend;
        }

        _localMinima.Clear();
    }

    private bool FixupEdgeIntersects()
    {
        // the edges added in here needn't be in order
        for (int i = 0; i < _edges.Count; i++)
        {
            Edge a = _edges[i];

            for (int j = i + 1; j < _edges.Count; j++)
            {
                Edge b = _edges[j];

                if (b.Left.Pt.X >= a.Right.Pt.X) break;

                if (b.Top.Pt.Y < a.Bottom.Pt.Y && b.Bottom.Pt.Y > a.Top.Pt.Y &&
                    SegmentsCross(b.Left.Pt, b.Right.Pt, a.Left.Pt, a.Right.Pt) && !RemoveIntersection(b, a))
                {
                    return false;
                }
            }
        }

        return true;
    }

    // splits one edge at an end of the other, if that's no further away than rounding could have moved it
    private bool RemoveIntersection(Edge a, Edge b)
    {
        Step();
        Corner closest = a.Left;
        Edge split = b;
        double distance = DistanceFromSegmentSqr(a.Left.Pt, b.Left.Pt, b.Right.Pt);
        Consider(a.Right, b);
        Consider(b.Left, a);
        Consider(b.Right, a);

        if (distance > 1) return false;

        Corner top = split.Top;
        top.Remove(split);
        MoveTop(split, closest);
        closest.IsInnerLocalMinimum = false;

        if (split.Bottom.IsInnerLocalMinimum && GetLocalMinimumAngle(split.Bottom) <= 0)
            split.Bottom.IsInnerLocalMinimum = false;

        CreateEdge(closest, top, split.Kind);
        return true;

        void Consider(Corner end, Edge edge)
        {
            double other = DistanceFromSegmentSqr(end.Pt, edge.Left.Pt, edge.Right.Pt);

            if (other >= distance) return;

            distance = other;
            split = edge;
            closest = end;
        }
    }

    private void MergeDupOrCollinearCorners()
    {
        Corner first = _corners[0];

        for (int i = 1; i < _corners.Count; i++)
        {
            Corner corner = _corners[i];

            if (corner.Pt != first.Pt)
            {
                first = corner;
                continue;
            }

            if (!corner.IsInnerLocalMinimum) first.IsInnerLocalMinimum = false;

            foreach (Edge edge in corner.Edges)
            {
                if (edge.Bottom == corner) edge.Bottom = first;
                else edge.Top = first;

                if (edge.Left == corner) edge.Left = first;
                else edge.Right = first;
            }

            first.Edges.AddRange(corner.Edges);
            corner.Edges.Clear();
            SplitCollinearEdges(first);
        }
    }

    // where one edge up from a corner covers another, splits it at the end of the shorter one
    private void SplitCollinearEdges(Corner corner)
    {
        for (int i = 0; i < corner.Edges.Count; i++)
        {
            Edge a = corner.Edges[i];

            if (a.IsHorizontal || a.Bottom != corner) continue;

            for (int j = i + 1; j < corner.Edges.Count; j++)
            {
                Edge b = corner.Edges[j];

                if (b.Bottom != corner || a.Top.Pt.Y == b.Top.Pt.Y ||
                    !Geometry.IsCollinear(a.Top.Pt, corner.Pt, b.Top.Pt))
                {
                    continue;
                }

                if (a.Top.Pt.Y < b.Top.Pt.Y) SplitEdge(a, b);
                else SplitEdge(b, a);

                break; // only two edges can be collinear
            }
        }
    }

    private void SplitEdge(Edge longer, Edge shorter)
    {
        Step();
        Corner top = longer.Top;
        top.Remove(longer);
        MoveTop(longer, shorter.Top);
        CreateEdge(shorter.Top, top, longer.Kind);
    }

    private static void MoveTop(Edge edge, Corner top)
    {
        if (edge.Left == edge.Top) edge.Left = top;
        else edge.Right = top;

        edge.Top = top;
        top.Edges.Add(edge);
    }

    // positive where the way down and the way up turn left
    private static double GetLocalMinimumAngle(Corner corner)
    {
        if (corner.Edges.Count < 2) throw new TriangulationException("an inner local minimum lost its edges");

        int up = corner.Edges[0].IsLeftBound ? 0 : 1;
        Point64 a = corner.Edges[1 - up].Top.Pt, b = corner.Pt, c = corner.Edges[up].Top.Pt;
        double abx = b.X - a.X, aby = b.Y - a.Y, cbx = b.X - c.X, cby = b.Y - c.Y;
        return Math.Atan2((abx * cby) - (aby * cbx), (abx * cbx) + (aby * cby));
    }
}
