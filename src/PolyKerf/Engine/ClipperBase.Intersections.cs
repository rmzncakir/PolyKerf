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
using System.Runtime.InteropServices;

namespace PolyKerf;

// Where edges cross within a scanbeam, and what a crossing does to the solution.
public abstract partial class ClipperBase
{
    private readonly struct IntersectListSort : ILess<IntersectNode>
    {
        public bool Less(in IntersectNode a, in IntersectNode b) =>
            a.Pt.Y == b.Pt.Y ? a.Pt.X < b.Pt.X : a.Pt.Y > b.Pt.Y;
    }

    // where a node is and where it was in the list
    private readonly record struct NodeKey(long Y, long X, int Index);

    private readonly struct NodeKeySort : ILess<NodeKey>
    {
        public bool Less(in NodeKey a, in NodeKey b) => a.Y == b.Y ? a.X < b.X : a.Y > b.Y;
    }

    // AEL positions [Lo, Hi), starting at edge First, whose CurrX order is broken.
    // Edges outside every window are already in place.
    private readonly record struct SelWindow(int Lo, int Hi, long MaxX, Active First);

    private readonly List<IntersectNode> _intersectNodes = [];
    private NodeKey[] _nodeKeys = [];
    private NodeKey[] _nodeKeySortBuffer = []; // shared by the sorts of all scanbeams
    private readonly List<SelWindow> _selWindows = [];
    private Active[] _selOrder = [];

    // Edges ending at the top of the scanbeam, chained in AEL order through NextAtTop.
    // Used only by the sorted-beam DoTopOfScanbeam that follows.
    private Active? _topEdges;

    private void DoIntersections(long topY)
    {
        _currXAtTop = false;

        if (!BuildIntersectList(topY)) return;

        ProcessIntersectList();
        _intersectNodes.Clear();
    }

    private void AddNewIntersectNode(Active e1, Active e2, long topY)
    {
        if (!Geometry.GetLineIntersectPt(e1.Bot, e1.Top, e2.Bot, e2.Top, out Point64 ip))
            ip = new Point64(e1.CurrX, topY); // parallel edges

        // rounding errors can occasionally place the calculated intersection
        // point either below or above the scanbeam, so check and correct ...
        if (ip.Y > _botY || ip.Y < topY)
        {
            double absDx1 = Math.Abs(e1.Dx);
            double absDx2 = Math.Abs(e2.Dx);

            if (absDx1 > 100 || absDx2 > 100)
            {
                // move onto the flatter edge, using only its part inside the scanbeam since
                // near parallel edges can meet far beyond it
                Active e = absDx1 > absDx2 ? e1 : e2;
                ip = Geometry.GetClosestPointOnSegment(ip,
                    new Point64(TopX(e, _botY), _botY), new Point64(TopX(e, topY), topY));

                // the projection is rounded in double, which can overshoot with huge coordinates
                ip.Y = Math.Clamp(ip.Y, topY, _botY);
            }
            else
            {
                ip.Y = ip.Y < topY ? topY : _botY;
                ip.X = TopX(absDx1 < absDx2 ? e1 : e2, ip.Y);
            }
        }

        _intersectNodes.Add(new IntersectNode(e1, e2, ip));
    }

    // e, at AEL position i, is left of maxX, the largest CurrX before it. Grows or starts the window that
    // ends at e so that it holds every earlier edge further right, merging the windows it reaches.
    private void AddToSelWindow(Active e, int i, long maxX)
    {
        long x = e.CurrX;
        int lo = i;
        Active first = e;

        while (true)
        {
            int windowBase = _selWindows.Count == 0 ? 0 : _selWindows[^1].Hi;

            for (Active? prev = first.PrevInAel; lo > windowBase && prev!.CurrX > x; prev = prev.PrevInAel)
            {
                first = prev;
                lo--;
            }

            if (lo > windowBase || _selWindows.Count == 0 || _selWindows[^1].MaxX <= x) break;

            lo = _selWindows[^1].Lo;
            first = _selWindows[^1].First;
            _selWindows.RemoveAt(_selWindows.Count - 1);
        }

        _selWindows.Add(new SelWindow(lo, i + 1, maxX, first));
    }

    // returns true when the edges are still sorted by CurrX (ie no intersections)
    private bool AdjustCurrXAndFindSelWindows(long topY)
    {
        _selWindows.Clear();
        _topEdges = null;
        Active? topTail = null;
        long maxX = long.MinValue;
        int i = 0;

        for (Active? e = _actives; e is not null; e = e.NextInAel, i++)
        {
            // it is safe to ignore 'joined' edges here because
            // if necessary they will be split in IntersectEdges()
            // Every edge spans the scanbeam, so this matches TopX() with one test. A vertical
            // edge has Dx == +/-0.0 and gets Bot.X from the formula.
            long x;

            if (topY == e.Top.Y)
            {
                x = e.Top.X;
                e.NextAtTop = null;

                if (topTail is null) _topEdges = e;
                else topTail.NextAtTop = e;

                topTail = e;
            }
            else
            {
                x = e.Bot.X + Geometry.RoundToInt64(e.Dx * (topY - e.Bot.Y));
            }

            e.CurrX = x;

            if (x < maxX) AddToSelWindow(e, i, maxX);
            else maxX = x;
        }

        return _selWindows.Count == 0;
    }

    // Merges the sorted ranges [lo, mid) and [mid, hi) of _selOrder in place. An edge taken from the right
    // range intersects every edge it passes, nearest first.
    private void MergeSelRange(int lo, int mid, int hi, long topY)
    {
        Active[] sel = _selOrder;

        if (sel[mid - 1].CurrX <= sel[mid].CurrX) return;

        while (lo < mid && mid < hi)
        {
            Active right = sel[mid];

            if (right.CurrX < sel[lo].CurrX)
            {
                for (int i = mid; i > lo; i--)
                {
                    AddNewIntersectNode(sel[i - 1], right, topY);
                    sel[i] = sel[i - 1];
                }

                sel[lo] = right;
                mid++;
            }

            lo++;
        }
    }

    private bool BuildIntersectList(long topY)
    {
        if (_actives?.NextInAel is null) return false;

        // Calculate edge positions at the top of the current scanbeam, and from this
        // we will determine the intersections required to reach these new positions.
        // If the edges are still in order there are no intersections, so the sort
        // can be skipped.
        if (AdjustCurrXAndFindSelWindows(topY))
        {
            _currXAtTop = true;
            return false;
        }

        // A stable bottom-up merge sort by CurrX finds the intersections, and only edges inside a window
        // ever move. Merge blocks stay aligned to the AEL head and windows are visited left to right, which
        // keeps the full sort's node order for intersections at the same point. _selOrder is indexed by AEL
        // position, though only the window slots are used.
        if (_selOrder.Length < _selWindows[^1].Hi)
            _selOrder = new Active[Math.Max(_selWindows[^1].Hi, 2 * _selOrder.Length)];

        foreach (SelWindow w in _selWindows)
        {
            Active? e = w.First;

            for (int k = w.Lo; k < w.Hi; k++, e = e!.NextInAel) _selOrder[k] = e!;
        }

        for (long half = 1; _selWindows.Count > 0; half <<= 1)
        {
            long block = half << 1;
            int kept = 0;

            for (int k = 0; k < _selWindows.Count; k++)
            {
                SelWindow w = _selWindows[k];
                long mid = w.Lo / block * block + half;

                if (mid <= w.Lo) mid += block;

                for (; mid < w.Hi; mid += block)
                    MergeSelRange((int)Math.Max(w.Lo, mid - half), (int)mid, (int)Math.Min(w.Hi, mid + half), topY);

                if (w.Lo / block != (w.Hi - 1) / block) _selWindows[kept++] = w;
            }

            _selWindows.RemoveRange(kept, _selWindows.Count - kept);
        }

        return _intersectNodes.Count > 0;
    }

    private void ProcessIntersectList()
    {
        // We now have a list of intersections required so that edges will be
        // correctly positioned at the top of the scanbeam. However, it's important
        // that edge intersections are processed from the bottom up, but it's also
        // crucial that intersections only occur between adjacent edges.

        // First we sort so intersections proceed in a bottom up order. The sort is
        // stable because the order of intersections at the same point changes the output
        SortIntersectNodes();

        // Now as we process these intersections, we must sometimes adjust the order
        // to ensure that intersecting edges are always adjacent ...
        for (int i = 0; i < _intersectNodes.Count; i++)
        {
            if (!EdgesAdjacentInAEL(_intersectNodes[i]))
            {
                int j = i + 1;

                while (!EdgesAdjacentInAEL(_intersectNodes[j])) j++;

                (_intersectNodes[i], _intersectNodes[j]) = (_intersectNodes[j], _intersectNodes[i]);
            }

            IntersectNode node = _intersectNodes[i];
            IntersectEdges(node.Edge1, node.Edge2, node.Pt);
            SwapPositionsInAEL(node.Edge1, node.Edge2);

            node.Edge1.CurrX = node.Pt.X;
            node.Edge2.CurrX = node.Pt.X;
            CheckJoinLeft(node.Edge2, node.Pt, true);
            CheckJoinRight(node.Edge1, node.Pt, true);
        }
    }

    // A node holds two references, so each move of one goes through a write barrier. Past a few nodes it's quicker
    // to sort their keys and then move each node once. Equal keys keep their order, so the result is the same.
    private void SortIntersectNodes()
    {
        Span<IntersectNode> nodes = CollectionsMarshal.AsSpan(_intersectNodes);

        // an insertion sort, which needs no buffer
        if (nodes.Length <= 16)
        {
            StableSort.Sort(nodes, new IntersectListSort());
            return;
        }

        if (_nodeKeys.Length < nodes.Length) _nodeKeys = new NodeKey[Math.Max(nodes.Length, 2 * _nodeKeys.Length)];

        Span<NodeKey> keys = _nodeKeys.AsSpan(0, nodes.Length);

        for (int i = 0; i < nodes.Length; i++) keys[i] = new NodeKey(nodes[i].Pt.Y, nodes[i].Pt.X, i);

        StableSort.Sort(keys, new NodeKeySort(), ref _nodeKeySortBuffer);

        // Each node goes where its key went. Following the cycles of that order moves it there without a copy of the
        // list. A key whose index is its own place is done.
        for (int start = 0; start < nodes.Length; start++)
        {
            if (keys[start].Index == start) continue;

            IntersectNode first = nodes[start];
            int to = start;

            for (int from = keys[to].Index; from != start; from = keys[to].Index)
            {
                nodes[to] = nodes[from];
                keys[to] = keys[to] with { Index = to };
                to = from;
            }

            nodes[to] = first;
            keys[to] = keys[to] with { Index = to };
        }
    }

    private static Active? FindEdgeWithMatchingLocMin(Active e)
    {
        for (Active? result = e.NextInAel; result is not null; result = result.NextInAel)
        {
            if (result.LocalMin == e.LocalMin) return result;
            if (!IsHorizontal(result) && e.Bot != result.Bot) break;
        }

        for (Active? result = e.PrevInAel; result is not null; result = result.PrevInAel)
        {
            if (result.LocalMin == e.LocalMin) return result;
            if (!IsHorizontal(result) && e.Bot != result.Bot) break;
        }

        return null;
    }

    private void IntersectEdges(Active e1, Active e2, Point64 pt)
    {
        if (_hasOpenPaths && (IsOpen(e1) || IsOpen(e2)))
        {
            if (!IsOpen(e2)) IntersectOpenEdge(e1, e2, pt);
            else if (!IsOpen(e1)) IntersectOpenEdge(e2, e1, pt);

            return;
        }

        if (IsJoined(e1)) Split(e1, pt);
        if (IsJoined(e2)) Split(e2, pt);

        bool isSamePolyType = IsSamePolyType(e1, e2);

        // UPDATE WINDING COUNTS...
        if (isSamePolyType)
        {
            if (_fillRule == FillRule.EvenOdd)
            {
                (e1.WindCnt, e2.WindCnt) = (e2.WindCnt, e1.WindCnt);
            }
            else
            {
                if (e1.WindCnt + e2.WindDx == 0) e1.WindCnt = -e1.WindCnt;
                else e1.WindCnt += e2.WindDx;

                if (e2.WindCnt - e1.WindDx == 0) e2.WindCnt = -e2.WindCnt;
                else e2.WindCnt -= e1.WindDx;
            }
        }
        else if (_fillRule != FillRule.EvenOdd)
        {
            e1.WindCnt2 += e2.WindDx;
            e2.WindCnt2 -= e1.WindDx;
        }
        else
        {
            e1.WindCnt2 = e1.WindCnt2 == 0 ? 1 : 0;
            e2.WindCnt2 = e2.WindCnt2 == 0 ? 1 : 0;
        }

        int e1Wc = FilledCount(e1.WindCnt);
        int e2Wc = FilledCount(e2.WindCnt);
        bool e1WcIs0Or1 = e1Wc is 0 or 1;
        bool e2WcIs0Or1 = e2Wc is 0 or 1;

        if ((!IsHotEdge(e1) && !e1WcIs0Or1) || (!IsHotEdge(e2) && !e2WcIs0Or1)) return;

        // NOW PROCESS THE INTERSECTION ...
        if (IsHotEdge(e1) && IsHotEdge(e2))
        {
            if (!e1WcIs0Or1 || !e2WcIs0Or1 || (!isSamePolyType && _clipType != ClipType.Xor))
            {
                AddLocalMaxPoly(e1, e2, pt);
            }
            else if (IsFront(e1) || e1.OutRec == e2.OutRec)
            {
                // this 'else if' condition isn't strictly needed but
                // it's sensible to split polygons that only touch at
                // a common vertex (not at common edges).
                AddLocalMaxPoly(e1, e2, pt);
                AddLocalMinPoly(e1, e2, pt);
            }
            else
            {
                AddOutPt(e1, pt);
                AddOutPt(e2, pt);
                SwapOutrecs(e1, e2);
            }
        }
        else if (IsHotEdge(e1))
        {
            AddOutPt(e1, pt);
            SwapOutrecs(e1, e2);
        }
        else if (IsHotEdge(e2))
        {
            AddOutPt(e2, pt);
            SwapOutrecs(e1, e2);
        }
        else if (!isSamePolyType)
        {
            AddLocalMinPoly(e1, e2, pt);
        }
        else if (e1Wc == 1 && e2Wc == 1)
        {
            int e1Wc2 = FilledCount(e1.WindCnt2);
            int e2Wc2 = FilledCount(e2.WindCnt2);
            bool areInOther = e1Wc2 > 0 && e2Wc2 > 0;
            bool areOutsideOther = e1Wc2 <= 0 && e2Wc2 <= 0;

            bool startsRing = _clipType switch
            {
                ClipType.Union => areOutsideOther,
                ClipType.Difference => GetPolyType(e1) == PathType.Clip ? areInOther : areOutsideOther,
                ClipType.Xor => true,
                _ => areInOther,
            };

            if (startsRing) AddLocalMinPoly(e1, e2, pt);
        }
    }

    // the winding count as the fill rule sees it: 0 is unfilled, and 1 is the edge of a filled region
    private int FilledCount(int windCnt) => _fillRule switch
    {
        FillRule.Positive => windCnt,
        FillRule.Negative => -windCnt,
        _ => Math.Abs(windCnt),
    };

    private void IntersectOpenEdge(Active edgeO, Active edgeC, Point64 pt)
    {
        if (IsJoined(edgeC)) Split(edgeC, pt); // needed for safety

        if (Math.Abs(edgeC.WindCnt) != 1) return;

        if (_clipType == ClipType.Union)
        {
            if (!IsHotEdge(edgeC)) return;
        }
        else if (GetPolyType(edgeC) == PathType.Subject)
        {
            return;
        }

        if (_fillRule == FillRule.Positive && edgeC.WindCnt != 1) return;
        if (_fillRule == FillRule.Negative && edgeC.WindCnt != -1) return;

        // toggle contribution ...
        if (IsHotEdge(edgeO))
        {
            AddOutPt(edgeO, pt);
            EndOpenPath(edgeO);
            return;
        }

        // horizontal edges can pass under open paths at a LocMins
        if (pt == edgeO.LocalMin.Vertex.Pt && !IsOpenEnd(edgeO.LocalMin.Vertex))
        {
            // find the other side of the LocMin and
            // if it's 'hot' join up with it ...
            Active? e3 = FindEdgeWithMatchingLocMin(edgeO);

            if (e3 is not null && IsHotEdge(e3))
            {
                edgeO.OutRec = e3.OutRec;

                if (edgeO.WindDx > 0) SetSides(e3.OutRec!, edgeO, e3);
                else SetSides(e3.OutRec!, e3, edgeO);

                return;
            }
        }

        StartOpenPath(edgeO, pt);
    }
}
