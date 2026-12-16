/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

namespace PolyKerf;

// The main loop: local minima, the active edge list (AEL) and the tops of edges.
public abstract partial class ClipperBase
{
    private protected bool ExecuteInternal(ClipType clipType, FillRule fillRule, bool usePolyTree)
    {
        _clipType = clipType;
        _fillRule = fillRule;
        _usingPolyTree = usePolyTree;
        Reset();

        if (clipType == ClipType.NoClip || !PopScanline(out long y)) return true;

        while (_succeeded)
        {
            InsertLocalMinimaIntoAEL(y);

            while (PopHorz() is { } e) DoHorizontal(e);

            if (_horzSegList.Count > 0)
            {
                ConvertHorzSegsToJoins();
                _horzSegList.Clear();
            }

            _botY = y; // bottom of scanbeam

            if (!PopScanline(out y)) break; // y new top of scanbeam

            DoIntersections(y);
            DoTopOfScanbeam(y);

            while (PopHorz() is { } e) DoHorizontal(e);
        }

        if (_succeeded) ProcessHorzJoins();

        return _succeeded;
    }

    private static bool IsValidAelOrder(Active resident, Active newcomer)
    {
        if (newcomer.CurrX != resident.CurrX) return newcomer.CurrX > resident.CurrX;

        // get the turning direction  a1.top, a2.bot, a2.top
        int i = Geometry.CrossProductSign(resident.Top, newcomer.Bot, newcomer.Top);

        if (i != 0) return i < 0;

        // edges must be collinear to get here
        // for starting open paths, place them according to
        // the direction they're about to turn
        if (!IsMaxima(resident) && resident.Top.Y > newcomer.Top.Y)
            return Geometry.CrossProductSign(newcomer.Bot, resident.Top, NextVertex(resident).Pt) <= 0;

        if (!IsMaxima(newcomer) && newcomer.Top.Y > resident.Top.Y)
            return Geometry.CrossProductSign(newcomer.Bot, newcomer.Top, NextVertex(newcomer).Pt) >= 0;

        long y = newcomer.Bot.Y;
        bool newcomerIsLeft = newcomer.IsLeftBound;

        // otherwise resident must also have just been inserted
        if (resident.Bot.Y != y || resident.LocalMin.Vertex.Pt.Y != y || resident.IsLeftBound != newcomerIsLeft)
            return newcomerIsLeft;

        if (Geometry.IsCollinear(PrevPrevVertex(resident).Pt, resident.Bot, resident.Top)) return true;

        // compare turning direction of the alternate bound
        int turn = Geometry.CrossProductSign(PrevPrevVertex(resident).Pt, newcomer.Bot, PrevPrevVertex(newcomer).Pt);
        return turn > 0 == newcomerIsLeft;
    }

    // finger is the left bound inserted just before e at the same y. The scan resumes there
    // when it and its predecessor lie strictly left of e, since only a skipped join partner
    // can precede the finger with a larger CurrX.
    private void InsertLeftEdge(Active e, Active? finger)
    {
        if (_actives is null)
        {
            e.PrevInAel = null;
            e.NextInAel = null;
            _actives = e;
            return;
        }

        if (!IsValidAelOrder(_actives, e))
        {
            e.PrevInAel = null;
            e.NextInAel = _actives;
            _actives.PrevInAel = e;
            _actives = e;
            return;
        }

        Active e2 = _actives;

        if (finger is not null && finger.CurrX < e.CurrX &&
            (finger.PrevInAel is null || finger.PrevInAel.CurrX < e.CurrX))
        {
            e2 = finger;
        }

        while (e2.NextInAel is not null && IsValidAelOrder(e2.NextInAel, e)) e2 = e2.NextInAel;

        if (e2.JoinWith == JoinWith.Right) e2 = e2.NextInAel!;

        InsertRightEdge(e2, e);
    }

    private static void InsertRightEdge(Active e, Active e2)
    {
        e2.NextInAel = e.NextInAel;

        if (e.NextInAel is not null) e.NextInAel.PrevInAel = e2;

        e2.PrevInAel = e;
        e.NextInAel = e2;
    }

    private Active NewActive()
    {
        if (_freeActives is null) return new Active();

        Active result = _freeActives;
        _freeActives = result.Jump;
        result.Reset();
        return result;
    }

    private Active NewBound(LocalMinima localMinima, bool isAscending)
    {
        Vertex vertex = localMinima.Vertex;
        Active e = NewActive();
        e.Bot = vertex.Pt;
        e.CurrX = e.Bot.X;
        e.WindDx = isAscending ? 1 : -1;
        e.VertexTop = isAscending ? vertex.Next : vertex.Prev;
        e.Top = e.VertexTop.Pt;
        e.LocalMin = localMinima;
        SetDx(e);
        return e;
    }

    private void InsertLocalMinimaIntoAEL(long botY)
    {
        Active? finger = null;

        // Add any local minima (if any) at BotY ...
        // nb: horizontal local minima edges should contain locMin.vertex.prev
        while (PopLocalMinima(botY) is { } localMinima)
        {
            VertexFlags flags = localMinima.Vertex.Flags;
            Active? descending = (flags & VertexFlags.OpenStart) != 0 ? null : NewBound(localMinima, false);
            Active? ascending = (flags & VertexFlags.OpenEnd) != 0 ? null : NewBound(localMinima, true);
            Active leftBound;
            Active? rightBound;

            if (descending is not null && ascending is not null)
            {
                bool swap = IsHorizontal(descending) ? IsHeadingRightHorz(descending)
                    : IsHorizontal(ascending) ? IsHeadingLeftHorz(ascending)
                    : descending.Dx < ascending.Dx;

                (leftBound, rightBound) = swap ? (ascending, descending) : (descending, ascending);
            }
            else
            {
                leftBound = (descending ?? ascending)!;
                rightBound = null;
            }

            bool contributing;
            leftBound.IsLeftBound = true;
            InsertLeftEdge(leftBound, finger);
            finger = leftBound;

            if (IsOpen(leftBound))
            {
                SetWindCountForOpenPathEdge(leftBound);
                contributing = IsContributingOpen(leftBound);
            }
            else
            {
                SetWindCountForClosedPathEdge(leftBound);
                contributing = IsContributingClosed(leftBound);
            }

            if (rightBound is not null)
            {
                rightBound.IsLeftBound = false;
                rightBound.WindCnt = leftBound.WindCnt;
                rightBound.WindCnt2 = leftBound.WindCnt2;
                InsertRightEdge(leftBound, rightBound);

                if (contributing)
                {
                    AddLocalMinPoly(leftBound, rightBound, leftBound.Bot, true);

                    if (!IsHorizontal(leftBound)) CheckJoinLeft(leftBound, leftBound.Bot);
                }

                while (rightBound.NextInAel is not null && IsValidAelOrder(rightBound.NextInAel, rightBound))
                {
                    IntersectEdges(rightBound, rightBound.NextInAel, rightBound.Bot);
                    SwapPositionsInAEL(rightBound, rightBound.NextInAel);
                }

                if (IsHorizontal(rightBound))
                {
                    PushHorz(rightBound);
                }
                else
                {
                    CheckJoinRight(rightBound, rightBound.Bot);
                    InsertScanline(rightBound.Top.Y);
                }
            }
            else if (contributing)
            {
                StartOpenPath(leftBound, leftBound.Bot);
            }

            if (IsHorizontal(leftBound)) PushHorz(leftBound);
            else InsertScanline(leftBound.Top.Y);
        }
    }

    private void PushHorz(Active e)
    {
        e.NextInSel = _sel;
        _sel = e;
    }

    private Active? PopHorz()
    {
        Active? e = _sel;

        if (e is not null) _sel = e.NextInSel;

        return e;
    }

    private static void TrimHorz(Active horzEdge, bool preserveCollinear)
    {
        bool wasTrimmed = false;
        Point64 pt = NextVertex(horzEdge).Pt;

        while (pt.Y == horzEdge.Top.Y)
        {
            // always trim 180 deg. spikes (in closed paths)
            // but otherwise break if preserveCollinear = true
            if (preserveCollinear && (pt.X < horzEdge.Top.X) != (horzEdge.Bot.X < horzEdge.Top.X)) break;

            horzEdge.VertexTop = NextVertex(horzEdge);
            horzEdge.Top = pt;
            wasTrimmed = true;

            if (IsMaxima(horzEdge)) break;

            pt = NextVertex(horzEdge).Pt;
        }

        if (wasTrimmed) SetDx(horzEdge); // +/-infinity
    }

    private void UpdateEdgeIntoAEL(Active e)
    {
        e.Bot = e.Top;
        e.VertexTop = NextVertex(e);
        e.Top = e.VertexTop.Pt;
        e.CurrX = e.Bot.X;
        SetDx(e);

        if (IsJoined(e)) Split(e, e.Bot);

        if (IsHorizontal(e))
        {
            if (!IsOpen(e)) TrimHorz(e, PreserveCollinear);

            return;
        }

        InsertScanline(e.Top.Y);

        // rounded TopX values can hide a wrong order between edges leaving a shared
        // vertex, so restore their order here rather than crossing them further on
        Active? prev = e.PrevInAel;

        while (prev is not null && prev.Bot == e.Bot && !IsHorizontal(prev) &&
            Geometry.CrossProductSign(prev.Top, e.Bot, e.Top) > 0)
        {
            IntersectEdges(prev, e, e.Bot);
            SwapPositionsInAEL(prev, e);
            prev = e.PrevInAel;
        }

        Active? next = e.NextInAel;

        while (next is not null && next.Bot == e.Bot && !IsHorizontal(next) &&
            Geometry.CrossProductSign(next.Top, e.Bot, e.Top) < 0)
        {
            IntersectEdges(e, next, e.Bot);
            SwapPositionsInAEL(e, next);
            next = e.NextInAel;
        }

        CheckJoinLeft(e, e.Bot);
        CheckJoinRight(e, e.Bot, true); // (#500)
    }

    private void DeleteFromAEL(Active e)
    {
        Active? prev = e.PrevInAel;
        Active? next = e.NextInAel;

        if (prev is null && next is null && e != _actives) return; // already deleted

        if (prev is not null) prev.NextInAel = next;
        else _actives = next;

        if (next is not null) next.PrevInAel = prev;

        // cleared so that a repeat call still sees the edge as deleted
        e.PrevInAel = null;
        e.NextInAel = null;
        e.Jump = _freeActives;
        _freeActives = e;
    }

    // precondition: e1 must be immediately to the left of e2
    private void SwapPositionsInAEL(Active e1, Active e2)
    {
        Active? next = e2.NextInAel;

        if (next is not null) next.PrevInAel = e1;

        Active? prev = e1.PrevInAel;

        if (prev is not null) prev.NextInAel = e2;

        e2.PrevInAel = prev;
        e2.NextInAel = e1;
        e1.PrevInAel = e2;
        e1.NextInAel = next;

        if (prev is null) _actives = e2;
    }

    private void DoIntermediateVertex(Active e)
    {
        if (IsHotEdge(e)) AddOutPt(e, e.Top);

        UpdateEdgeIntoAEL(e);

        if (IsHorizontal(e)) PushHorz(e); // horizontals are processed later
    }

    private void DoTopOfScanbeam(long y)
    {
        if (_currXAtTop)
        {
            // On a sorted beam every CurrX is already at y and only the edges ending at y change. Nothing
            // below reorders the edges still to be visited, so visiting them in their AEL order matches the
            // walk further down. A deleted edge keeps its NextAtTop until it's used again for a new bound.
            for (Active? top = _topEdges; top is not null; top = top.NextAtTop)
            {
                // a maxima partner deleted by an earlier DoMaxima
                if (top.PrevInAel is null && top.NextInAel is null && top != _actives) continue;

                if (IsMaxima(top)) DoMaxima(top);
                else DoIntermediateVertex(top);
            }

            return;
        }

        Active? e = _actives;

        while (e is not null)
        {
            // nb: 'e' will never be horizontal here
            if (e.Top.Y == y)
            {
                e.CurrX = e.Top.X;

                if (IsMaxima(e))
                {
                    e = DoMaxima(e); // TOP OF BOUND (MAXIMA)
                    continue;
                }

                DoIntermediateVertex(e);
            }
            else
            {
                e.CurrX = TopX(e, y);
            }

            e = e.NextInAel;
        }
    }

    private Active? DoMaxima(Active e)
    {
        Active? prevE = e.PrevInAel;
        Active? nextE = e.NextInAel;

        if (IsOpenEnd(e))
        {
            if (IsHotEdge(e)) AddOutPt(e, e.Top);

            if (!IsHorizontal(e))
            {
                if (IsHotEdge(e)) EndOpenPath(e);

                DeleteFromAEL(e);
            }

            return nextE;
        }

        Active? maxPair = GetMaximaPair(e);

        if (maxPair is null) return nextE; // the pair is horizontal

        if (IsJoined(e)) Split(e, e.Top);
        if (IsJoined(maxPair)) Split(maxPair, maxPair.Top);

        // only non-horizontal maxima here.
        // process any edges between maxima pair ...
        while (nextE != maxPair)
        {
            IntersectEdges(e, nextE!, e.Top);
            SwapPositionsInAEL(e, nextE!);
            nextE = e.NextInAel;
        }

        if (IsHotEdge(e)) AddLocalMaxPoly(e, maxPair, e.Top);

        DeleteFromAEL(e);
        DeleteFromAEL(maxPair);
        return prevE is not null ? prevE.NextInAel : _actives;
    }
}
