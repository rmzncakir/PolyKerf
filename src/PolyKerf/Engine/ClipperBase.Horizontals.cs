/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PolyKerf;

// Horizontal edges, and joining solution rings along them.
public abstract partial class ClipperBase
{
    private readonly struct HorzSegSorter : ILess<HorzSegment>
    {
        public bool Less(in HorzSegment a, in HorzSegment b)
        {
            if (a.RightOp is null || b.RightOp is null) return a.RightOp is not null;

            return b.LeftOp.Pt.X > a.LeftOp.Pt.X;
        }
    }

    private readonly List<HorzSegment> _horzSegList = [];
    private readonly List<HorzJoin> _horzJoinList = [];

    private static OutPt GetLastOp(Active hotEdge)
    {
        OutRec outrec = hotEdge.OutRec!;
        OutPt result = outrec.Pts!;
        return hotEdge == outrec.FrontEdge ? result : result.Next;
    }

    private void AddTrialHorzJoin(OutPt op)
    {
        if (op.OutRec.IsOpen) return;

        _horzSegList.Add(new HorzSegment(op));
    }

    private static bool ResetHorzDirection(Active horz, Vertex? maxVertex, out long horzLeft, out long horzRight)
    {
        if (horz.Bot.X == horz.Top.X)
        {
            // the horizontal edge is going nowhere ...
            horzLeft = horz.CurrX;
            horzRight = horz.CurrX;
            Active? e = horz.NextInAel;

            while (e is not null && e.VertexTop != maxVertex) e = e.NextInAel;

            return e is not null;
        }

        if (horz.CurrX < horz.Top.X)
        {
            horzLeft = horz.CurrX;
            horzRight = horz.Top.X;
            return true;
        }

        horzLeft = horz.Top.X;
        horzRight = horz.CurrX;
        return false; // right to left
    }

    /*******************************************************************************
    * Notes: Horizontal edges (HEs) at scanline intersections (ie at the top or    *
    * bottom of a scanbeam) are processed as if layered.The order in which HEs     *
    * are processed doesn't matter. HEs intersect with the bottom vertices of      *
    * other HEs[#] and with non-horizontal edges [*]. Once these intersections     *
    * are completed, intermediate HEs are 'promoted' to the next edge in their     *
    * bounds, and they in turn may be intersected[%] by other HEs.                 *
    *                                                                              *
    * eg: 3 horizontals at a scanline:    /   |                     /           /  *
    *              |                     /    |     (HE3)o ========%========== o   *
    *              o ======= o(HE2)     /     |         /         /                *
    *          o ============#=========*======*========#=========o (HE1)           *
    *         /              |        /       |       /                            *
    *******************************************************************************/
    private void DoHorizontal(Active horz)
    {
        bool horzIsOpen = IsOpen(horz);
        long y = horz.Bot.Y;
        Vertex? vertexMax = horzIsOpen ? GetCurrYMaximaVertexOpen(horz) : GetCurrYMaximaVertex(horz);
        bool isLeftToRight = ResetHorzDirection(horz, vertexMax, out long horzLeft, out long horzRight);

        if (IsHotEdge(horz)) AddTrialHorzJoin(AddOutPt(horz, new Point64(horz.CurrX, y)));

        while (true) // loop through consec. horizontal edges
        {
            Active? e = isLeftToRight ? horz.NextInAel : horz.PrevInAel;

            while (e is not null)
            {
                if (e.VertexTop == vertexMax)
                {
                    if (IsHotEdge(horz) && IsJoined(e)) Split(e, e.Top);

                    if (IsHotEdge(horz))
                    {
                        while (horz.VertexTop != vertexMax)
                        {
                            AddOutPt(horz, horz.Top);
                            UpdateEdgeIntoAEL(horz);
                        }

                        if (isLeftToRight) AddLocalMaxPoly(horz, e, horz.Top);
                        else AddLocalMaxPoly(e, horz, horz.Top);
                    }

                    DeleteFromAEL(e);
                    DeleteFromAEL(horz);
                    return;
                }

                // if horzEdge is a maxima, keep going until we reach
                // its maxima pair, otherwise check for break conditions
                if (vertexMax != horz.VertexTop || IsOpenEnd(horz))
                {
                    // otherwise stop when 'e' is beyond the end of the horizontal line
                    if (isLeftToRight ? e.CurrX > horzRight : e.CurrX < horzLeft) break;

                    if (e.CurrX == horz.Top.X && !IsHorizontal(e))
                    {
                        Point64 next = NextVertex(horz).Pt;
                        long topX = TopX(e, next.Y);

                        // with open paths we'll only break once past horz's end,
                        // otherwise we'll only break when horz's outslope is greater than e's
                        bool mayPassEnd = IsOpen(e) && !IsSamePolyType(e, horz) && !IsHotEdge(e);

                        if (isLeftToRight ? topX > next.X : topX < next.X) break;
                        if (!mayPassEnd && topX == next.X) break;
                    }
                }

                var pt = new Point64(e.CurrX, horz.Bot.Y);

                if (isLeftToRight)
                {
                    IntersectEdges(horz, e, pt);
                    SwapPositionsInAEL(horz, e);
                    CheckJoinLeft(e, pt);
                    horz.CurrX = e.CurrX;
                    e = horz.NextInAel;
                }
                else
                {
                    IntersectEdges(e, horz, pt);
                    SwapPositionsInAEL(e, horz);
                    CheckJoinRight(e, pt);
                    horz.CurrX = e.CurrX;
                    e = horz.PrevInAel;
                }

                // nb: The outrec containing the op added by IntersectEdges
                // above may no longer be associated with horzEdge.
                if (IsHotEdge(horz)) AddTrialHorzJoin(GetLastOp(horz));
            }

            // check if we've finished with (consecutive) horizontals ...
            if (horzIsOpen && IsOpenEnd(horz)) // ie open at top
            {
                if (IsHotEdge(horz))
                {
                    AddOutPt(horz, horz.Top);
                    EndOpenPath(horz);
                }

                DeleteFromAEL(horz);
                return;
            }

            if (NextVertex(horz).Pt.Y != horz.Top.Y) break;

            // still more horizontals in bound to process ...
            if (IsHotEdge(horz)) AddOutPt(horz, horz.Top);

            UpdateEdgeIntoAEL(horz);
            isLeftToRight = ResetHorzDirection(horz, vertexMax, out horzLeft, out horzRight);
        }

        if (IsHotEdge(horz)) AddTrialHorzJoin(AddOutPt(horz, horz.Top));

        UpdateEdgeIntoAEL(horz); // end of an intermediate horiz.
    }

    private static void FixOutRecPts(OutRec outrec)
    {
        OutPt op = outrec.Pts!;

        do
        {
            op.OutRec = outrec;
            op = op.Next;
        } while (op != outrec.Pts);
    }

    private static Rect64 FixOutRecPtsGetBounds(OutRec outrec)
    {
        OutPt op = outrec.Pts!;
        long left = op.Pt.X, top = op.Pt.Y, right = left, bottom = top;

        do
        {
            op.OutRec = outrec;
            left = Math.Min(left, op.Pt.X);
            right = Math.Max(right, op.Pt.X);
            top = Math.Min(top, op.Pt.Y);
            bottom = Math.Max(bottom, op.Pt.Y);
            op = op.Next;
        } while (op != outrec.Pts);

        return new Rect64(left, top, right, bottom);
    }

    private static bool SetHorzSegHeadingForward(ref HorzSegment hs, OutPt opP, OutPt opN)
    {
        if (opP.Pt.X == opN.Pt.X) return false;

        hs.LeftToRight = opP.Pt.X < opN.Pt.X;
        (hs.LeftOp, hs.RightOp) = hs.LeftToRight ? (opP, opN) : (opN, opP);
        return true;
    }

    private static bool UpdateHorzSegment(ref HorzSegment hs)
    {
        OutPt op = hs.LeftOp;
        OutRec outrec = GetRealOutRec(op.OutRec)!;
        long currY = op.Pt.Y;
        OutPt opP = op, opN = op;

        if (outrec.FrontEdge is not null)
        {
            OutPt opA = outrec.Pts!, opZ = opA.Next;

            while (opP != opZ && opP.Prev.Pt.Y == currY) opP = opP.Prev;
            while (opN != opA && opN.Next.Pt.Y == currY) opN = opN.Next;
        }
        else
        {
            while (opP.Prev != opN && opP.Prev.Pt.Y == currY) opP = opP.Prev;
            while (opN.Next != opP && opN.Next.Pt.Y == currY) opN = opN.Next;
        }

        bool result = SetHorzSegHeadingForward(ref hs, opP, opN) && !hs.LeftOp.HasHorz;

        if (result) hs.LeftOp.HasHorz = true;
        else hs.RightOp = null; // (for sorting)

        return result;
    }

    private void ConvertHorzSegsToJoins()
    {
        Span<HorzSegment> segs = CollectionsMarshal.AsSpan(_horzSegList);
        int count = 0;

        foreach (ref HorzSegment hs in segs)
            if (UpdateHorzSegment(ref hs)) count++;

        if (count < 2) return;

        StableSort.Sort(segs, new HorzSegSorter());

        // The segments after hs1 stay sorted by left end until a join moves an hs2's LeftOp to another x. While they do,
        // once one starts at or past hs1's right end the rest do too
        bool sorted = true;

        for (int i = 0; i < count - 1; i++)
        {
            ref HorzSegment hs1 = ref segs[i];

            for (int j = i + 1; j < count; j++)
            {
                ref HorzSegment hs2 = ref segs[j];

                if (hs2.LeftOp.Pt.X >= hs1.RightOp!.Pt.X)
                {
                    if (sorted) break;

                    continue;
                }

                if (hs2.LeftToRight == hs1.LeftToRight || hs2.RightOp!.Pt.X <= hs1.LeftOp.Pt.X) continue;

                long hs2LeftX = hs2.LeftOp.Pt.X;
                long currY = hs1.LeftOp.Pt.Y;

                if (hs1.LeftToRight)
                {
                    while (hs1.LeftOp.Next.Pt.Y == currY && hs1.LeftOp.Next.Pt.X <= hs2.LeftOp.Pt.X)
                        hs1.LeftOp = hs1.LeftOp.Next;

                    while (hs2.LeftOp.Prev.Pt.Y == currY && hs2.LeftOp.Prev.Pt.X <= hs1.LeftOp.Pt.X)
                        hs2.LeftOp = hs2.LeftOp.Prev;

                    _horzJoinList.Add(new HorzJoin(DuplicateOp(hs1.LeftOp, true), DuplicateOp(hs2.LeftOp, false)));
                }
                else
                {
                    while (hs1.LeftOp.Prev.Pt.Y == currY && hs1.LeftOp.Prev.Pt.X <= hs2.LeftOp.Pt.X)
                        hs1.LeftOp = hs1.LeftOp.Prev;

                    while (hs2.LeftOp.Next.Pt.Y == currY && hs2.LeftOp.Next.Pt.X <= hs1.LeftOp.Pt.X)
                        hs2.LeftOp = hs2.LeftOp.Next;

                    _horzJoinList.Add(new HorzJoin(DuplicateOp(hs2.LeftOp, true), DuplicateOp(hs1.LeftOp, false)));
                }

                sorted = sorted && hs2.LeftOp.Pt.X == hs2LeftX;
            }
        }
    }

    private static void MoveSplits(OutRec fromOr, OutRec toOr)
    {
        toOr.Splits ??= [];

        foreach (OutRec split in fromOr.Splits!)
            if (split != toOr) toOr.Splits.Add(split); // #987

        fromOr.Splits.Clear();
    }

    private void ProcessHorzJoins()
    {
        // A ring that splits off one piece after another leaves the long rest in or2 each time, then splits that again.
        // Bounds taken while relabelling the rest spare walking it for each of the piece's points
        OutRec? lastSplit = null;

        foreach (HorzJoin j in _horzJoinList)
        {
            OutRec or1 = GetRealOutRec(j.Op1.OutRec)!;
            OutRec or2 = GetRealOutRec(j.Op2.OutRec)!;
            OutPt op1b = j.Op1.Next;
            OutPt op2b = j.Op2.Prev;
            j.Op1.Next = j.Op2;
            j.Op2.Prev = j.Op1;
            op1b.Prev = op2b;
            op2b.Next = op1b;

            if (or1 == or2) // 'join' is really a split
            {
                or1.IsSweepRing = false;
                or2 = NewOutRec();
                or2.Pts = op1b;
                Rect64? or2Bounds = null;

                if (_usingPolyTree && or1 == lastSplit) or2Bounds = FixOutRecPtsGetBounds(or2);
                else FixOutRecPts(or2);

                // if or1.Pts has moved to or2 then update or1.Pts!!
                if (or1.Pts!.OutRec == or2)
                {
                    or1.Pts = j.Op1;
                    or1.Pts.OutRec = or1;
                }

                if (_usingPolyTree) // #498, #520, #584, D#576, #618
                {
                    if (Path2ContainsPath1(or1.Pts, or2.Pts, or2Bounds))
                    {
                        (or1.Pts, or2.Pts) = (or2.Pts, or1.Pts);
                        FixOutRecPts(or1);
                        FixOutRecPts(or2);
                        or2.Owner = or1; // or2 is now inside or1
                    }
                    else if (Path2ContainsPath1(or2.Pts, or1.Pts))
                    {
                        or2.Owner = or1;
                    }
                    else
                    {
                        or2.Owner = or1.Owner;
                    }

                    (or1.Splits ??= []).Add(or2);
                    lastSplit = or2;
                }
                else
                {
                    or2.Owner = or1;
                }
            }
            else // joining, not splitting
            {
                if (!or2.IsSweepRing || or1.IsSweepOuter != or2.IsSweepOuter) or1.IsSweepRing = false;

                // the sweep's side tests against or2 say nothing about or1, so a chain through or2 must stop
                or2.IsSweepRing = false;
                or2.Pts = null;

                if (_usingPolyTree)
                {
                    SetOwner(or2, or1);

                    if (or2.Splits is not null) MoveSplits(or2, or1); // #618
                }
                else
                {
                    or2.Owner = or1;
                }
            }
        }
    }
}
