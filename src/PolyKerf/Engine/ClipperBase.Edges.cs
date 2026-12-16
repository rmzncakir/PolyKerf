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

// Small questions about edges in the AEL and the vertices they come from.
public abstract partial class ClipperBase
{
    private static bool IsOdd(int val) => (val & 1) != 0;

    private static bool IsHotEdge(Active e) => e.OutRec is not null;

    private static bool IsOpen(Active e) => e.LocalMin.IsOpen;

    private static bool IsOpenEnd(Vertex v) => (v.Flags & (VertexFlags.OpenStart | VertexFlags.OpenEnd)) != 0;

    private static bool IsOpenEnd(Active e) => IsOpenEnd(e.VertexTop);

    private static Active? GetPrevHotEdge(Active e)
    {
        Active? prev = e.PrevInAel;

        while (prev is not null && (IsOpen(prev) || !IsHotEdge(prev))) prev = prev.PrevInAel;

        return prev;
    }

    private static bool IsFront(Active e) => e == e.OutRec!.FrontEdge;

    /*******************************************************************************
    *  Dx:                             0(90deg)                                    *
    *                                  |                                           *
    *               +inf (180deg) <--- o ---> -inf (0deg)                          *
    *******************************************************************************/
    private static double GetDx(Point64 pt1, Point64 pt2)
    {
        double dy = pt2.Y - pt1.Y;

        if (dy != 0) return (pt2.X - pt1.X) / dy;

        return pt2.X > pt1.X ? double.MinValue : double.MaxValue;
    }

    private static long TopX(Active e, long currentY)
    {
        if (currentY == e.Top.Y || e.Top.X == e.Bot.X) return e.Top.X;
        if (currentY == e.Bot.Y) return e.Bot.X;

        return e.Bot.X + Geometry.RoundToInt64(e.Dx * (currentY - e.Bot.Y));
    }

    private static bool IsHorizontal(Active e) => e.Top.Y == e.Bot.Y;

    private static bool IsHeadingRightHorz(Active e) => e.Dx == double.MinValue;

    private static bool IsHeadingLeftHorz(Active e) => e.Dx == double.MaxValue;

    private static PathType GetPolyType(Active e) => e.LocalMin.PolyType;

    private static bool IsSamePolyType(Active e1, Active e2) => e1.LocalMin.PolyType == e2.LocalMin.PolyType;

    private static void SetDx(Active e) => e.Dx = GetDx(e.Bot, e.Top);

    private static Vertex NextVertex(Active e) => e.WindDx > 0 ? e.VertexTop.Next : e.VertexTop.Prev;

    // Gets the (inverted Y-axis) top of the alternate edge (ie left or right bound) during edge insertion.
    private static Vertex PrevPrevVertex(Active e) =>
        e.WindDx > 0 ? e.VertexTop.Prev.Prev : e.VertexTop.Next.Next;

    private static bool IsMaxima(Vertex v) => (v.Flags & VertexFlags.LocalMax) != 0;

    private static bool IsMaxima(Active e) => IsMaxima(e.VertexTop);

    private static Vertex? GetCurrYMaximaVertexOpen(Active e)
    {
        Vertex result = e.VertexTop;

        if (e.WindDx > 0)
        {
            while (result.Next.Pt.Y == result.Pt.Y && (result.Flags & (VertexFlags.OpenEnd | VertexFlags.LocalMax)) == 0)
                result = result.Next;
        }
        else
        {
            while (result.Prev.Pt.Y == result.Pt.Y && (result.Flags & (VertexFlags.OpenEnd | VertexFlags.LocalMax)) == 0)
                result = result.Prev;
        }

        return IsMaxima(result) ? result : null;
    }

    private static Vertex? GetCurrYMaximaVertex(Active e)
    {
        Vertex result = e.VertexTop;

        if (e.WindDx > 0)
            while (result.Next.Pt.Y == result.Pt.Y) result = result.Next;
        else
            while (result.Prev.Pt.Y == result.Pt.Y) result = result.Prev;

        return IsMaxima(result) ? result : null;
    }

    private static Active? GetMaximaPair(Active e)
    {
        Active? e2 = e.NextInAel;

        while (e2 is not null && e2.VertexTop != e.VertexTop) e2 = e2.NextInAel;

        return e2;
    }

    private static bool OutrecIsAscending(Active hotEdge) => hotEdge == hotEdge.OutRec!.FrontEdge;

    private static bool EdgesAdjacentInAEL(in IntersectNode inode) =>
        inode.Edge1.NextInAel == inode.Edge2 || inode.Edge1.PrevInAel == inode.Edge2;

    private static bool IsJoined(Active e) => e.JoinWith != JoinWith.NoJoin;
}
