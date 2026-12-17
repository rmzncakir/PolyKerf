/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System.Collections.Generic;

namespace PolyKerf;

// Deciding whether a small loop left by rounding is part of the solution.
public abstract partial class ClipperBase
{
    // Rounding a neck narrower than a unit can twist it into an X, leaving a triangular loop beyond it with the
    // opposite sign. The loop is a real region when, at a point Q inside it and inside the rest of the ring, the
    // input's answer is the one the loop claims, and no point of the loop farther than NearDist from the input can
    // differ from Q. The answer changes only across input edges and the ring's winding only across its own edges, so
    // each such edge entering the loop may leave beyond it, as seen from Q, only a piece within NearDist of one input
    // edge. No other ring may enter the loop. A path or ring wholly inside the loop and beyond NearDist of its sides
    // is left out, its winding at Q too, since the loop claims only the region around it. A PolyTree may already have
    // nested such a ring under the rest of the ring instead of under the loop, so there it still counts.
    //
    // Clipper2 rules the loop out when an edge leaves more beyond it. Here the loop stays if keeping it makes more of it
    // right than wrong, since the answer can be the same on both sides of such an edge. Measuring that takes doubles,
    // which are precise enough only near the loop's first corner, the nearer the narrower the loop is. A loop that
    // reaches farther, or that such an edge enters from farther out, goes as in Clipper2.
    //
    // Rounding, or the doubles that look for crossings, can also split off a large loop where a corner of the ring
    // touches one of its edges. It's judged the same way, and as no edge cuts most such loops, the tests are exact.
    //
    // With mayWait, waitsFor is the unjudged twist around the loop, if there is one. The answer is then false for now.
    private bool IsTwistARegion(OutRec twist, bool mayWait, out OutRec? waitsFor)
    {
        waitsFor = null;
        OutRec? outrec = twist.IsTwist ? twist.Owner : null;
        var loop = new TwistLoop(twist.Pts!);

        if (!loop.IsUsable) return false;

        // a small triangle is a region only when it has room for a point NearDist from each of its sides
        if (IsVerySmallTriangle(twist.Pts!) && !loop.HasRoom()) return false;

        int loopWind = 0;

        if (!loop.AddOwnWinding(ref loopWind)) return false;

        var nearEdges = new List<(Point64 A, Point64 B)>();
        int subjWind = 0, clipWind = 0;
        bool isCut = false;

        // cutting the loop into pieces needs it, and every edge that enters it, near enough
        bool canCut = loop.IsSmall;

        foreach (LocalMinima lm in _minimaList)
        {
            if (lm.IsOpen) continue;

            ref int wind = ref lm.PolyType == PathType.Clip ? ref clipWind : ref subjWind;
            Vertex v = lm.Vertex;

            // each closed path's edges run from one local minimum to the next
            do
            {
                Point64 u0 = v.Pt;
                Point64 u1 = v.Next.Pt;
                v = v.Next;

                // a path only partly this deep still vetoes the loop at its edge with exactly one deep end
                if (loop.IsDeep(u0) && loop.IsDeep(u1)) continue;
                if (!loop.AddEdgeWinding(u0, u1, ref wind)) return false;
                if (!loop.IsInReach(u0, u1)) continue;

                if (loop.IsEnteredBy(u0, u1))
                {
                    canCut &= loop.IsLocal(u0) && loop.IsLocal(u1);
                    isCut |= !loop.CutIsNear(u0, u1, u0, u1);
                }

                nearEdges.Add((u0, u1));
            } while ((v.Flags & VertexFlags.LocalMin) == 0);
        }

        int restWind = 0, otherWind = 0;

        foreach (OutRec ring in _outrecList)
        {
            if (ring == twist || ring.IsOpen || !IsValidClosedPath(ring.Pts)) continue;

            int twistWind = 0;
            ref int wind = ref ring == outrec ? ref restWind : ref ring.IsPending ? ref twistWind : ref otherWind;
            OutPt op = ring.Pts!;

            do
            {
                Point64 u = op.Pt;
                Point64 v = op.Next.Pt;
                op = op.Next;

                if (ring != outrec && !_usingPolyTree && loop.IsDeep(u) && loop.IsDeep(v)) continue;
                if (!loop.AddEdgeWinding(u, v, ref wind)) return false;
                if (!loop.IsEnteredBy(u, v)) continue;
                if (ring != outrec) return false;

                canCut &= loop.IsLocal(u) && loop.IsLocal(v);

                // as with input edges: rounding can move a corner of the ring into a loop that is a large region
                if (!nearEdges.Exists(s => loop.CutIsNear(u, v, s.A, s.B))) isCut = true;
            } while (op != ring.Pts);

            if (twistWind == 0) continue;

            // a twist not yet judged may still go, so a small triangle waits for it
            if (!mayWait) return false;

            waitsFor = ring;
        }

        if (waitsFor is not null) return false;

        // inside an outer ring the loop claims a hole with nothing else there, and inside a hole ring an island. In a
        // PolyTree the loop becomes a child of the ring, so the ring must be at the depth its winding claims.
        if (loopWind == 0) return false;

        if (outrec is null)
        {
            // a lone small triangle claims an island where nothing else is filled, or a hole in one outer ring
            if (otherWind != (loopWind > 0 ? 0 : 1)) return false;

            restWind = -loopWind;
        }
        else if (restWind != -loopWind || otherWind != (restWind > 0 ? 0 : 1) ||
            (_usingPolyTree && (outrec.PolyPath is null || outrec.PolyPath.IsHole != restWind < 0)))
        {
            return false;
        }

        return isCut
            ? canCut && IsBetterKept(loop, loopWind, outrec, outrec is null ? otherWind : restWind + otherWind)
            : IsFilledAt(subjWind, clipWind) == restWind < 0;
    }

    // Whether more of the loop is right with it than without it. The input's edges and those of the rest of the ring cut it
    // into pieces, and each is the one or the other.
    private bool IsBetterKept(TwistLoop loop, int loopWind, OutRec? outrec, int windWithout)
    {
        var cuts = new List<TwistLoop.Cut>();
        var seen = new HashSet<Vertex>();
        int subjWind = 0, clipWind = 0;

        foreach (LocalMinima lm in _minimaList)
        {
            // each path once, and those wholly inside the loop not at all, as above
            if (lm.IsOpen || seen.Contains(lm.Vertex) || IsDeepPath(loop, lm.Vertex, seen)) continue;

            bool isClip = lm.PolyType == PathType.Clip;
            ref int wind = ref isClip ? ref clipWind : ref subjWind;
            Vertex v = lm.Vertex;

            do
            {
                if (!loop.AddEdgeWinding(v.Pt, v.Next.Pt, ref wind)) return false;
                if (loop.IsEnteredBy(v.Pt, v.Next.Pt))
                    cuts.Add(new TwistLoop.Cut(v.Pt, v.Next.Pt, isClip ? TwistLoop.CutKind.Clip : TwistLoop.CutKind.Subject));

                v = v.Next;
            } while (v != lm.Vertex);
        }

        if (outrec is not null)
        {
            OutPt op = outrec.Pts!;

            do
            {
                if (loop.IsEnteredBy(op.Pt, op.Next.Pt)) cuts.Add(new TwistLoop.Cut(op.Pt, op.Next.Pt, TwistLoop.CutKind.Ring));

                op = op.Next;
            } while (op != outrec.Pts);
        }

        if (cuts.Count > TwistLoop.MaxCuts) return false;

        double gain = 0, area = 0;

        foreach (TwistLoop.Piece piece in loop.GetPieces(cuts))
        {
            area += piece.Area;
            int expected = IsFilledAt(subjWind + piece.SubjChange, clipWind + piece.ClipChange) ? 1 : 0;
            int without = windWithout + piece.RingChange;

            if (without + loopWind == expected) gain += piece.Area;
            else if (without == expected) gain -= piece.Area;
        }

        // a tie keeps Clipper2's result
        return gain > 1e-6 * area;
    }

    // whether a path lies wholly inside the loop, not near its sides. Adds its local minima to those seen.
    private static bool IsDeepPath(TwistLoop loop, Vertex start, HashSet<Vertex> seen)
    {
        bool isDeep = true;
        Vertex v = start;

        do
        {
            isDeep = isDeep && loop.IsDeep(v.Pt);

            if ((v.Flags & VertexFlags.LocalMin) != 0) seen.Add(v);

            v = v.Next;
        } while (v != start);

        return isDeep;
    }

    private bool IsFilledAt(int subjWind, int clipWind)
    {
        bool subj = IsFilledWinding(subjWind);
        bool clip = IsFilledWinding(clipWind);
        return _clipType switch
        {
            ClipType.Intersection => subj && clip,
            ClipType.Union => subj || clip,
            ClipType.Difference => subj && !clip,
            _ => subj != clip,
        };
    }

    private bool IsFilledWinding(int wind) => _fillRule switch
    {
        FillRule.EvenOdd => IsOdd(wind),
        FillRule.NonZero => wind != 0,
        FillRule.Positive => wind > 0,
        _ => wind < 0,
    };
}
