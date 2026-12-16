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

// Small operations on the rings of the solution and their records.
public abstract partial class ClipperBase
{
    private static bool IsInvalidPath(OutPt? op) => op is null || op.Next == op;

    private static int PointCount(OutPt op)
    {
        OutPt op2 = op;
        int cnt = 0;

        do
        {
            op2 = op2.Next;
            cnt++;
        } while (op2 != op);

        return cnt;
    }

    private static OutPt DisposeOutPt(OutPt op)
    {
        op.Prev.Next = op.Next;
        op.Next.Prev = op.Prev;
        return op.Next;
    }

    private static void DisposeOutPts(OutRec outrec)
    {
        outrec.Pts = null;
        outrec.IsDisposed = true;
    }

    private static void SetSides(OutRec outrec, Active startEdge, Active endEdge)
    {
        outrec.FrontEdge = startEdge;
        outrec.BackEdge = endEdge;
    }

    private static void SwapOutrecs(Active e1, Active e2)
    {
        OutRec? or1 = e1.OutRec;
        OutRec? or2 = e2.OutRec;

        if (or1 == or2)
        {
            (or1!.FrontEdge, or1.BackEdge) = (or1.BackEdge, or1.FrontEdge);
            return;
        }

        if (or1 is not null)
        {
            if (e1 == or1.FrontEdge) or1.FrontEdge = e2;
            else or1.BackEdge = e2;
        }

        if (or2 is not null)
        {
            if (e2 == or2.FrontEdge) or2.FrontEdge = e1;
            else or2.BackEdge = e1;
        }

        e1.OutRec = or2;
        e2.OutRec = or1;
    }

    // https://en.wikipedia.org/wiki/Shoelace_formula
    private static double Area(OutPt op)
    {
        double result = 0.0;
        OutPt op2 = op;

        do
        {
            result += (double)(op2.Prev.Pt.Y + op2.Pt.Y) * (op2.Prev.Pt.X - op2.Pt.X);
            op2 = op2.Next;
        } while (op2 != op);

        return result * 0.5;
    }

    private static double AreaTriangle(Point64 pt1, Point64 pt2, Point64 pt3) =>
        (double)(pt3.Y + pt1.Y) * (pt3.X - pt1.X) +
        (double)(pt1.Y + pt2.Y) * (pt1.X - pt2.X) +
        (double)(pt2.Y + pt3.Y) * (pt2.X - pt3.X);

    private static void ReverseOutPts(OutPt? op)
    {
        if (op is null) return;

        OutPt op1 = op;

        do
        {
            OutPt op2 = op1.Next;
            op1.Next = op1.Prev;
            op1.Prev = op2;
            op1 = op2;
        } while (op1 != op);
    }

    private static void SwapFrontBackSides(OutRec outrec)
    {
        (outrec.FrontEdge, outrec.BackEdge) = (outrec.BackEdge, outrec.FrontEdge);
        outrec.Pts = outrec.Pts!.Next;
    }

    private static OutRec? GetRealOutRec(OutRec? outrec)
    {
        while (outrec is not null && outrec.Pts is null) outrec = outrec.Owner;

        return outrec;
    }

    // prevents an outrec owning itself either directly or indirectly
    private static bool IsValidOwner(OutRec outrec, OutRec? testOwner)
    {
        while (testOwner is not null && testOwner != outrec) testOwner = testOwner.Owner;

        return testOwner is null;
    }

    private static void UncoupleOutRec(Active e)
    {
        OutRec? outrec = e.OutRec;

        if (outrec is null) return;

        outrec.FrontEdge!.OutRec = null;
        outrec.BackEdge!.OutRec = null;
        outrec.FrontEdge = null;
        outrec.BackEdge = null;
    }

    private static bool PtsReallyClose(Point64 pt1, Point64 pt2) =>
        Math.Abs(pt1.X - pt2.X) < 2 && Math.Abs(pt1.Y - pt2.Y) < 2;

    private static bool IsVerySmallTriangle(OutPt op) =>
        op.Next.Next == op.Prev &&
        (PtsReallyClose(op.Prev.Pt, op.Next.Pt) ||
         PtsReallyClose(op.Pt, op.Next.Pt) ||
         PtsReallyClose(op.Pt, op.Prev.Pt));

    private static bool IsValidClosedPath(OutPt? op) =>
        op is not null && op.Next != op && op.Next != op.Prev && !IsVerySmallTriangle(op);

    private static void SetOwner(OutRec outrec, OutRec newOwner, bool outrecIsNew = false)
    {
        OutRec? owner = GetRealOutRec(newOwner.Owner);

        if (owner != newOwner.Owner)
        {
            newOwner.Owner = owner;
            newOwner.IsSweepRing = false;
        }

        // no owner chain can reach a new outrec, so the climb, as long as the input nests deep, is skipped
        if (!outrecIsNew && !IsValidOwner(outrec, newOwner))
        {
            newOwner.Owner = outrec.Owner;
            newOwner.IsSweepRing = false;
        }

        outrec.Owner = newOwner;
    }

    private static PointInPolygonResult PointInOpPolygon(Point64 pt, OutPt op)
    {
        if (op == op.Next || op.Prev == op.Next) return PointInPolygonResult.IsOutside;

        OutPt op2 = op;

        do
        {
            if (op.Pt.Y != pt.Y) break;

            op = op.Next;
        } while (op != op2);

        if (op.Pt.Y == pt.Y) return PointInPolygonResult.IsOutside; // not a proper polygon

        bool isInside = false;
        bool isAbove = op.Pt.Y < pt.Y;
        bool startingAbove = isAbove;
        op2 = op.Next;

        while (op2 != op)
        {
            if (isAbove)
                while (op2 != op && op2.Pt.Y < pt.Y) op2 = op2.Next;
            else
                while (op2 != op && op2.Pt.Y > pt.Y) op2 = op2.Next;

            if (op2 == op) break;

            // must have touched or crossed the pt.Y horizontal
            // and this must happen an even number of times
            Point64 curr = op2.Pt;
            Point64 prev = op2.Prev.Pt;

            if (curr.Y == pt.Y)
            {
                if (curr.X == pt.X || (curr.Y == prev.Y && (pt.X < prev.X) != (pt.X < curr.X)))
                    return PointInPolygonResult.IsOn;

                op2 = op2.Next;

                if (op2 == op) break;

                continue;
            }

            if (pt.X < curr.X && pt.X < prev.X)
            {
                // only edges crossing on the left matter
            }
            else if (pt.X > prev.X && pt.X > curr.X)
            {
                isInside = !isInside;
            }
            else
            {
                int i = Geometry.CrossProductSign(prev, curr, pt);

                if (i == 0) return PointInPolygonResult.IsOn;
                if ((i < 0) == isAbove) isInside = !isInside;
            }

            isAbove = !isAbove;
            op2 = op2.Next;
        }

        if (isAbove != startingAbove)
        {
            int i = Geometry.CrossProductSign(op2.Prev.Pt, op2.Pt, pt);

            if (i == 0) return PointInPolygonResult.IsOn;
            if ((i < 0) == isAbove) isInside = !isInside;
        }

        return isInside ? PointInPolygonResult.IsInside : PointInPolygonResult.IsOutside;
    }

    // Outside the ring's bounds a point is outside the ring, which PointInOpPolygon finds only after walking all of it
    private static PointInPolygonResult PointInOpPolygon(Point64 pt, OutPt op, in Rect64 bounds)
    {
        if (pt.X < bounds.left || pt.X > bounds.right || pt.Y < bounds.top || pt.Y > bounds.bottom)
            return PointInPolygonResult.IsOutside;

        return PointInOpPolygon(pt, op);
    }

    private static Path64 GetCleanPath(OutPt op)
    {
        var result = new Path64();
        OutPt op2 = op;

        while (op2.Next != op &&
            ((op2.Pt.X == op2.Next.Pt.X && op2.Pt.X == op2.Prev.Pt.X) ||
             (op2.Pt.Y == op2.Next.Pt.Y && op2.Pt.Y == op2.Prev.Pt.Y)))
        {
            op2 = op2.Next;
        }

        result.Add(op2.Pt);
        OutPt prevOp = op2;
        op2 = op2.Next;

        while (op2 != op)
        {
            if ((op2.Pt.X != op2.Next.Pt.X || op2.Pt.X != prevOp.Pt.X) &&
                (op2.Pt.Y != op2.Next.Pt.Y || op2.Pt.Y != prevOp.Pt.Y))
            {
                result.Add(op2.Pt);
                prevOp = op2;
            }

            op2 = op2.Next;
        }

        return result;
    }

    private enum Containment
    {
        No,
        Yes,
        Unclear,
    }

    // accommodates rounding errors that can cause path micro intersections
    private static Containment ContainsRing(OutPt op1, OutPt op2, StripeIndex? index, Rect64? op2Bounds)
    {
        PointInPolygonResult pip = PointInPolygonResult.IsOn;
        OutPt op = op1;

        do
        {
            PointInPolygonResult result = index is not null ? index.PointInPolygon(op.Pt)
                : op2Bounds is { } bounds ? PointInOpPolygon(op.Pt, op2, bounds)
                : PointInOpPolygon(op.Pt, op2);

            if (result != PointInPolygonResult.IsOn)
            {
                if (result == pip) return pip == PointInPolygonResult.IsInside ? Containment.Yes : Containment.No;

                pip = result;
            }

            op = op.Next;
        } while (op != op1);

        return Containment.Unclear;
    }

    private static bool Path2ContainsPath1(OutPt op1, OutPt op2, Rect64? op2Bounds = null, StripeIndex? index = null) =>
        ContainsRing(op1, op2, index, op2Bounds) switch
        {
            Containment.Yes => true,
            Containment.No => false,
            // result unclear, so try again using cleaned paths (#973)
            _ => Geometry.Path2ContainsPath1(GetCleanPath(op1), GetCleanPath(op2)),
        };

    // Path2ContainsPath1 with an index kept on the owner. Small owners and rings
    // that don't suit an index are tested edge by edge, and the results match.
    private static bool Path2ContainsPath1Indexed(OutPt op1, OutRec owner, int indexThreshold)
    {
        if (owner.Path.Count <= indexThreshold) return Path2ContainsPath1(op1, owner.Pts!);

        owner.PipIndex ??= new StripeIndex(owner.Pts);
        return Path2ContainsPath1(op1, owner.Pts!, index: owner.PipIndex.IsEmpty ? null : owner.PipIndex);
    }
}
