/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System;

namespace PolyKerf;

// Building the rings of the solution while sweeping, and cleaning them afterwards.
public abstract partial class ClipperBase
{
    private void AddLocalMinPoly(Active e1, Active e2, Point64 pt, bool isNew = false)
    {
        OutRec outrec = NewOutRec();
        e1.OutRec = outrec;
        e2.OutRec = outrec;

        if (IsOpen(e1))
        {
            outrec.IsOpen = true;

            if (e1.WindDx > 0) SetSides(outrec, e1, e2);
            else SetSides(outrec, e2, e1);
        }
        else
        {
            Active? prevHotEdge = GetPrevHotEdge(e1);

            // e.WindDx is the winding direction of the **input** paths
            // and unrelated to the winding direction of output polygons.
            // Output orientation is determined by e.OutRec.FrontEdge which is
            // the ascending edge (see AddLocalMinPoly).
            if (prevHotEdge is not null)
            {
                if (_usingPolyTree) SetOwner(outrec, prevHotEdge.OutRec!, true);

                if (OutrecIsAscending(prevHotEdge) == isNew) SetSides(outrec, e2, e1);
                else SetSides(outrec, e1, e2);
            }
            else if (isNew)
            {
                SetSides(outrec, e1, e2);
            }
            else
            {
                SetSides(outrec, e2, e1);
            }
        }

        outrec.Pts = new OutPt(pt, outrec);
    }

    private void AddLocalMaxPoly(Active e1, Active e2, Point64 pt)
    {
        if (IsJoined(e1)) Split(e1, pt);
        if (IsJoined(e2)) Split(e2, pt);

        if (IsFront(e1) == IsFront(e2))
        {
            if (IsOpenEnd(e1))
            {
                SwapFrontBackSides(e1.OutRec!);
            }
            else if (IsOpenEnd(e2))
            {
                SwapFrontBackSides(e2.OutRec!);
            }
            else
            {
                _succeeded = false;
                return;
            }
        }

        OutPt result = AddOutPt(e1, pt);

        if (e1.OutRec == e2.OutRec)
        {
            OutRec outrec = e1.OutRec!;
            outrec.Pts = result;

            if (_usingPolyTree)
            {
                Active? e = GetPrevHotEdge(e1);
                outrec.IsSweepRing = true;
                outrec.IsSweepOuter = IsFront(e1);

                if (e is null) outrec.Owner = null;
                else SetOwner(outrec, e.OutRec!);

                // nb: outrec.Owner here is likely NOT the real
                // owner but this will be checked in RecursiveCheckOwners()
            }

            UncoupleOutRec(e1);

            if (outrec.Owner is not null && outrec.Owner.FrontEdge is null) outrec.Owner = GetRealOutRec(outrec.Owner);
        }
        // and to preserve the winding orientation of outrec ...
        else if (IsOpen(e1) ? e1.WindDx < 0 : e1.OutRec!.Idx < e2.OutRec!.Idx)
        {
            JoinOutrecPaths(e1, e2);
        }
        else
        {
            JoinOutrecPaths(e2, e1);
        }
    }

    private static void JoinOutrecPaths(Active e1, Active e2)
    {
        // join e2 outrec path onto e1 outrec path and then delete e2 outrec path
        // pointers. (NB Only very rarely do the joining ends share the same coords.)
        OutRec or1 = e1.OutRec!;
        OutRec or2 = e2.OutRec!;
        OutPt p1St = or1.Pts!;
        OutPt p2St = or2.Pts!;
        OutPt p1End = p1St.Next;
        OutPt p2End = p2St.Next;
        bool isFront = IsFront(e1);

        p2End.Prev = p1St;
        p1St.Next = p2End;
        p2St.Next = p1End;
        p1End.Prev = p2St;

        if (isFront)
        {
            or1.Pts = p2St;
            or1.FrontEdge = or2.FrontEdge;

            if (or1.FrontEdge is not null) or1.FrontEdge.OutRec = or1;
        }
        else
        {
            or1.BackEdge = or2.BackEdge;

            if (or1.BackEdge is not null) or1.BackEdge.OutRec = or1;
        }

        // after joining, the e2.OutRec must contains no vertices ...
        or2.FrontEdge = null;
        or2.BackEdge = null;
        or2.Pts = null;

        if (IsOpenEnd(e1))
        {
            or2.Pts = or1.Pts;
            or1.Pts = null;
        }
        else
        {
            SetOwner(or2, or1);
            or2.IsJoined = !or2.IsOpen;
        }

        // and e1 and e2 are maxima and are about to be dropped from the Actives list.
        e1.OutRec = null;
        e2.OutRec = null;
    }

    private OutRec NewOutRec()
    {
        var result = new OutRec(_outrecList.Count);
        _outrecList.Add(result);
        return result;
    }

    private static OutPt InsertOpAfter(OutPt op, Point64 pt, OutRec outrec)
    {
        var result = new OutPt(pt, outrec) { Prev = op, Next = op.Next };
        op.Next.Prev = result;
        op.Next = result;
        return result;
    }

    private static OutPt DuplicateOp(OutPt op, bool insertAfter) =>
        InsertOpAfter(insertAfter ? op : op.Prev, op.Pt, op.OutRec);

    private static OutPt AddOutPt(Active e, Point64 pt)
    {
        // OutRec.Pts: a circular doubly-linked-list of OutPt where ...
        // opFront[.Prev]* ~~~> opBack & opBack == opFront.Next
        OutRec outrec = e.OutRec!;
        bool toFront = IsFront(e);
        OutPt opFront = outrec.Pts!;
        OutPt opBack = opFront.Next;

        if (toFront)
        {
            if (pt == opFront.Pt) return opFront;
        }
        else if (pt == opBack.Pt)
        {
            return opBack;
        }

        OutPt newOp = InsertOpAfter(opFront, pt, outrec);

        if (toFront) outrec.Pts = newOp;

        return newOp;
    }

    private void StartOpenPath(Active e, Point64 pt)
    {
        OutRec outrec = NewOutRec();
        outrec.IsOpen = true;

        if (e.WindDx > 0) outrec.FrontEdge = e;
        else outrec.BackEdge = e;

        e.OutRec = outrec;
        outrec.Pts = new OutPt(pt, outrec);
    }

    private static void EndOpenPath(Active e)
    {
        if (IsFront(e)) e.OutRec!.FrontEdge = null;
        else e.OutRec!.BackEdge = null;

        e.OutRec = null;
    }

    private void Split(Active e, Point64 pt)
    {
        (Active left, Active right) = e.JoinWith == JoinWith.Right ? (e, e.NextInAel!) : (e.PrevInAel!, e);
        left.JoinWith = JoinWith.NoJoin;
        right.JoinWith = JoinWith.NoJoin;
        AddLocalMinPoly(left, right, pt, true);
    }

    private void CheckJoinLeft(Active e, Point64 pt, bool checkCurrX = false)
    {
        if (e.PrevInAel is { } prev && CanJoin(e, prev, pt, checkCurrX ? 0.25 : null)) Join(prev, e, e, pt);
    }

    private void CheckJoinRight(Active e, Point64 pt, bool checkCurrX = false)
    {
        if (e.NextInAel is { } next && CanJoin(e, next, pt, checkCurrX ? 0.35 : null)) Join(e, next, e, pt);
    }

    // Whether e, which passes through pt, runs on from there along its neighbour. Without maxDistSqrd
    // the edges must have the same CurrX.
    private static bool CanJoin(Active e, Active neighbour, Point64 pt, double? maxDistSqrd)
    {
        if (!IsHotEdge(e) || !IsHotEdge(neighbour) ||
            IsHorizontal(e) || IsHorizontal(neighbour) ||
            IsOpen(e) || IsOpen(neighbour))
        {
            return false;
        }

        // avoid trivial joins
        if ((pt.Y < e.Top.Y + 2 || pt.Y < neighbour.Top.Y + 2) && (e.Bot.Y > pt.Y || neighbour.Bot.Y > pt.Y))
            return false;

        if (maxDistSqrd is { } max)
        {
            if (Geometry.PerpendicDistFromLineSqrd(pt, neighbour.Bot, neighbour.Top) > max) return false;
        }
        else if (e.CurrX != neighbour.CurrX)
        {
            return false;
        }

        if (!Geometry.IsCollinear(e.Top, pt, neighbour.Top)) return false;

        // pt is exact at e's own vertex, where a rounded x match can hide a gap between the edges
        return pt != e.Bot || Geometry.IsCollinear(neighbour.Bot, pt, neighbour.Top);
    }

    private void Join(Active left, Active right, Active e, Point64 pt)
    {
        // The region between the edges ends at pt, and linking their ends without pt would cut it off. If it's a gap, the
        // original doesn't add pt. That's right only where rounding can have made the gap.
        if (left.OutRec != right.OutRec && (IsFront(left) || IsWide(GetLastOp(left).Pt, pt, GetLastOp(right).Pt))) AddOutPt(e, pt);

        if (left.OutRec == right.OutRec) AddLocalMaxPoly(left, right, pt);
        else if (left.OutRec!.Idx < right.OutRec!.Idx) JoinOutrecPaths(left, right);
        else JoinOutrecPaths(right, left);

        left.JoinWith = JoinWith.Right;
        right.JoinWith = JoinWith.Left;
    }

    /// <summary>Whether a triangle is so high on its longest side that rounding its points can't have made it of nothing.</summary>
    private static bool IsWide(Point64 pt1, Point64 pt2, Point64 pt3)
    {
        double twiceArea = ((double)(pt1.X - pt2.X) * (pt3.Y - pt2.Y)) - ((double)(pt1.Y - pt2.Y) * (pt3.X - pt2.X));
        double longestSqr = Math.Max(Geometry.DistanceSqr(pt1, pt2),
            Math.Max(Geometry.DistanceSqr(pt2, pt3), Geometry.DistanceSqr(pt3, pt1)));

        // crossings are calculated with 53 bits, so beyond them a point moves by more than a unit
        double size = Math.Max(Math.Abs((double)pt2.X), Math.Abs((double)pt2.Y)) + Math.Sqrt(longestSqr);
        double minHeight = Math.Max(2, size / (1L << 50));

        return Geometry.Sqr(twiceArea) > Geometry.Sqr(minHeight) * longestSqr;
    }

    private void CleanCollinear(OutRec? outrec)
    {
        outrec = GetRealOutRec(outrec);

        if (outrec is null || outrec.IsOpen) return;

        // rings split off while cleaning are triangles, which cleaning leaves as they are, so by a twist's turn every ring
        // but the pending twists has its final winding
        bool judged = outrec.IsPending;
        OutPt startOp = outrec.Pts!;

        if (startOp.Next == startOp || startOp.Next == startOp.Prev ||
            (judged && !IsTwistARegion(outrec, false, out _)))
        {
            DisposeOutPts(outrec);
            return;
        }

        outrec.IsPending = false;
        OutPt op2 = startOp;

        while (true)
        {
            // NB if PreserveCollinear == true, then only remove 180 deg. spikes
            if (Geometry.IsCollinear(op2.Prev.Pt, op2.Pt, op2.Next.Pt) &&
                (op2.Pt == op2.Prev.Pt || op2.Pt == op2.Next.Pt || !PreserveCollinear ||
                 Geometry.DotProduct(op2.Prev.Pt, op2.Pt, op2.Next.Pt) < 0))
            {
                if (op2 == outrec.Pts) outrec.Pts = op2.Prev;

                op2 = DisposeOutPt(op2);

                if (op2.Next == op2 || op2.Next == op2.Prev)
                {
                    DisposeOutPts(outrec);
                    return;
                }

                startOp = op2;
                continue;
            }

            op2 = op2.Next;

            if (op2 == startOp) break;
        }

        FixSelfIntersects(outrec);

        // a very small triangle, whether cleaning or splitting left it, stays only where the input shows it's a region.
        // It waits at the end of the list for a twist around it to be judged, and then lies inside it if it stays.
        if (judged || outrec.Pts is null || !IsVerySmallTriangle(outrec.Pts)) return;
        if (IsTwistARegion(outrec, true, out OutRec? twist)) return;

        if (twist is null)
        {
            DisposeOutPts(outrec);
            return;
        }

        OutRec later = NewOutRec();
        later.Owner = twist;
        later.IsPending = true;
        later.Pts = outrec.Pts;
        DisposeOutPts(outrec);
        FixOutRecPts(later);
    }

    private void DoSplitOp(OutRec outrec, OutPt splitOp)
    {
        // splitOp.Prev -> splitOp &&
        // splitOp.Next -> splitOp.Next.Next are intersecting
        OutPt prevOp = splitOp.Prev;
        OutPt nextNextOp = splitOp.Next.Next;
        outrec.Pts = prevOp;
        Geometry.GetLineIntersectPt(prevOp.Pt, splitOp.Pt, splitOp.Next.Pt, nextNextOp.Pt, out Point64 ip);

        double area1 = Area(outrec.Pts);
        double absArea1 = Math.Abs(area1);

        if (absArea1 < 2)
        {
            DisposeOutPts(outrec);
            return;
        }

        double area2 = AreaTriangle(ip, splitOp.Pt, splitOp.Next.Pt);
        double absArea2 = Math.Abs(area2);
        outrec.IsSweepRing = false;

        // de-link splitOp and splitOp.Next from the path
        // while inserting the intersection point
        nextNextOp.Prev = prevOp;
        prevOp.Next = nextNextOp;

        if (ip != prevOp.Pt && ip != nextNextOp.Pt) InsertOpAfter(prevOp, ip, prevOp.OutRec);

        // area1 is the path's area *before* splitting, whereas area2 is
        // the area of the triangle containing splitOp & splitOp.Next.
        // So the only way for these areas to have the same sign is if
        // the split triangle is larger than the path containing prevOp or
        // if there's more than one self-intersection.
        // A smaller loop of the opposite sign is a twist. It becomes a candidate hole (or island) of the ring, which
        // CleanCollinear discards unless the input shows it is a real region.
        bool isTwist = absArea2 <= absArea1 && area2 > 0 != area1 > 0;

        if (absArea2 < 1) return;

        OutRec newOr = NewOutRec();
        newOr.Owner = isTwist ? outrec : outrec.Owner;
        newOr.IsTwist = isTwist;
        newOr.IsPending = isTwist;
        splitOp.OutRec = newOr;
        splitOp.Next.OutRec = newOr;
        var newOp = new OutPt(ip, newOr) { Prev = splitOp.Next, Next = splitOp };
        newOr.Pts = newOp;
        splitOp.Prev = newOp;
        splitOp.Next.Next = newOp;

        if (!_usingPolyTree || isTwist) return;

        if (Path2ContainsPath1(prevOp, newOp)) newOr.Splits = [outrec];
        else (outrec.Splits ??= []).Add(newOr);
    }

    private void FixSelfIntersects(OutRec outrec)
    {
        OutPt op2 = outrec.Pts!;

        if (op2.Prev == op2.Next.Next) return; // because triangles can't self-intersect

        while (true)
        {
            if (Geometry.SegmentsIntersect(op2.Prev.Pt, op2.Pt, op2.Next.Pt, op2.Next.Next.Pt))
            {
                if (op2 == outrec.Pts || op2.Next == outrec.Pts) outrec.Pts = outrec.Pts!.Prev;

                DoSplitOp(outrec, op2);

                if (outrec.Pts is null) return;

                op2 = outrec.Pts;

                if (op2.Prev == op2.Next.Next) return; // again, because triangles can't self-intersect

                continue;
            }

            op2 = op2.Next;

            if (op2 == outrec.Pts) return;
        }
    }
}
