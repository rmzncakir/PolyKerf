/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2024                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)            *
*******************************************************************************/

using System;
using System.Collections.Generic;

namespace PolyKerf;

internal enum JoinWith
{
    NoJoin,
    Left,
    Right,
}

[Flags]
internal enum VertexFlags
{
    Empty = 0,
    OpenStart = 1,
    OpenEnd = 2,
    LocalMax = 4,
    LocalMin = 8,
}

internal sealed class Vertex(Point64 pt)
{
    public readonly Point64 Pt = pt;
    public Vertex Next = null!;
    public Vertex Prev = null!;
    public VertexFlags Flags;
}

internal sealed class LocalMinima(Vertex vertex, PathType polyType, bool isOpen)
{
    public readonly Vertex Vertex = vertex;
    public readonly PathType PolyType = polyType;
    public readonly bool IsOpen = isOpen;
}

/// <summary>A vertex of a ring in the clipping solution.</summary>
internal sealed class OutPt
{
    public Point64 Pt;
    public OutPt Next;
    public OutPt Prev;
    public OutRec OutRec;

    /// <summary>Whether the point is already the left end of a horizontal segment.</summary>
    public bool HasHorz;

    public OutPt(Point64 pt, OutRec outrec)
    {
        Pt = pt;
        OutRec = outrec;
        Next = this;
        Prev = this;
    }
}

/// <summary>A path in the clipping solution. Edges in the AEL refer to one while they form part of the solution.</summary>
internal sealed class OutRec(int idx)
{
    public readonly int Idx = idx;
    public OutRec? Owner;
    public Active? FrontEdge;
    public Active? BackEdge;
    public OutPt? Pts;
    public PolyPath? PolyPath;
    public List<OutRec>? Splits;
    public OutRec? RecursiveSplit;
    public Rect64 Bounds;
    public readonly Path64 Path = [];
    public bool IsOpen;

    // a loop split off as a twist lies inside its owner, and is pending until judged
    public bool IsTwist;
    public bool IsPending;

    // the sweep's type for a ring it closed, until a split or redirect makes it stale
    public bool IsSweepRing;
    public bool IsSweepOuter;

    // placed where the sweep nests it, so rings the sweep put beside it can share its parent
    public bool NestsAsSweep;

    // joined into its owner before closing, so the sweep nests rings beside it as beside its owner
    public bool IsJoined;

    // emptied other than by a join, so its owner doesn't stand in for it
    public bool IsDisposed;

    /// <summary>Built while nesting paths in a tree, when the ring no longer changes.</summary>
    public StripeIndex? PipIndex;
}

// UP and DOWN here are premised on Y-axis positive down displays, which is
// the orientation used in Clipper's development.

/// <summary>An edge crossed by the current scanbeam, linked from left to right in the active edge list (AEL).</summary>
internal sealed class Active
{
    public Active? NextInAel;

    /// <summary>The x at the current scanline.</summary>
    public long CurrX;

    public double Dx;
    public Point64 Bot;
    public Point64 Top;
    public Active? NextAtTop;
    public Active? PrevInAel;

    /// <summary>1 or -1 depending on the winding direction.</summary>
    public int WindDx;

    public int WindCnt;

    /// <summary>The winding count of the other path type.</summary>
    public int WindCnt2;

    public bool IsLeftBound;
    public JoinWith JoinWith;

    /// <summary>The next horizontal waiting to be processed.</summary>
    public Active? NextInSel;

    /// <summary>Links the edges that wait to be used again.</summary>
    public Active? Jump;

    public OutRec? OutRec;
    public Vertex VertexTop = null!;

    /// <summary>The bottom of the edge's bound.</summary>
    public LocalMinima LocalMin = null!;

    public Active() => Reset();

    public void Reset()
    {
        NextInAel = null;
        CurrX = 0;
        Dx = 0;
        Bot = default;
        Top = default;
        NextAtTop = null;
        PrevInAel = null;
        WindDx = 1;
        WindCnt = 0;
        WindCnt2 = 0;
        IsLeftBound = false;
        JoinWith = JoinWith.NoJoin;
        NextInSel = null;
        Jump = null;
        OutRec = null;
        VertexTop = null!;
        LocalMin = null!;
    }
}

internal readonly struct IntersectNode(Active edge1, Active edge2, Point64 pt)
{
    public readonly Point64 Pt = pt;
    public readonly Active Edge1 = edge1;
    public readonly Active Edge2 = edge2;
}

internal struct HorzSegment(OutPt op)
{
    public OutPt LeftOp = op;
    public OutPt? RightOp;
    public bool LeftToRight = true;
}

internal readonly struct HorzJoin(OutPt ltr, OutPt rtl)
{
    public readonly OutPt Op1 = ltr;
    public readonly OutPt Op2 = rtl;
}

/// <summary>A y range of input that the sweep crosses without the active edge list emptying.</summary>
internal struct SweepBand(long top, long bottom, bool isSmall)
{
    public long Top = top;
    public long Bottom = bottom;
    public bool IsSmall = isSmall;
}
