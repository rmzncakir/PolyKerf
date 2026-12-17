/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System;

namespace PolyKerf;

// Winding counts, and whether an edge bounds the solution.
public abstract partial class ClipperBase
{
    private bool IsContributingClosed(Active e)
    {
        bool isOnFillEdge = _fillRule switch
        {
            FillRule.NonZero => Math.Abs(e.WindCnt) == 1,
            FillRule.Positive => e.WindCnt == 1,
            FillRule.Negative => e.WindCnt == -1,
            _ => true,
        };

        if (!isOnFillEdge) return false;

        bool isInOther = _fillRule switch
        {
            FillRule.Positive => e.WindCnt2 > 0,
            FillRule.Negative => e.WindCnt2 < 0,
            _ => e.WindCnt2 != 0,
        };

        return _clipType switch
        {
            ClipType.Intersection => isInOther,
            ClipType.Union => !isInOther,
            ClipType.Difference => GetPolyType(e) == PathType.Subject ? !isInOther : isInOther,
            ClipType.Xor => true,
            _ => false,
        };
    }

    private bool IsContributingOpen(Active e)
    {
        (bool isInClip, bool isInSubj) = _fillRule switch
        {
            FillRule.Positive => (e.WindCnt2 > 0, e.WindCnt > 0),
            FillRule.Negative => (e.WindCnt2 < 0, e.WindCnt < 0),
            _ => (e.WindCnt2 != 0, e.WindCnt != 0),
        };

        return _clipType switch
        {
            ClipType.Intersection => isInClip,
            ClipType.Union => !isInSubj && !isInClip,
            _ => !isInClip,
        };
    }

    private void SetWindCountForClosedPathEdge(Active e)
    {
        // Wind counts refer to polygon regions not edges, so here an edge's WindCnt
        // indicates the higher of the wind counts for the two regions touching the
        // edge. (NB Adjacent regions can only ever have their wind counts differ by
        // one. Also, open paths have no meaningful wind directions or counts.)
        Active? e2 = e.PrevInAel;
        PathType pt = GetPolyType(e);

        // find the nearest closed path edge of the same PolyType in AEL (heading left)
        while (e2 is not null && (GetPolyType(e2) != pt || IsOpen(e2))) e2 = e2.PrevInAel;

        if (e2 is null)
        {
            e.WindCnt = e.WindDx;
            e2 = _actives;
        }
        else if (_fillRule == FillRule.EvenOdd)
        {
            e.WindCnt = e.WindDx;
            e.WindCnt2 = e2.WindCnt2;
            e2 = e2.NextInAel;
        }
        else
        {
            // NonZero, positive, or negative filling here ...
            // if e's WindCnt is in the SAME direction as its WindDx, then polygon
            // filling will be on the right of 'e'.
            // NB neither e2.WindCnt nor e2.WindDx should ever be 0.
            bool isOutside = e2.WindCnt * e2.WindDx < 0;

            if (isOutside && Math.Abs(e2.WindCnt) <= 1)
                e.WindCnt = e.WindDx; // now outside all polys of same polytype so set own WC
            else if (e2.WindDx * e.WindDx < 0)
                e.WindCnt = e2.WindCnt; // reversing direction so use the same WC
            else
                e.WindCnt = e2.WindCnt + e.WindDx; // otherwise change the WC by 1

            e.WindCnt2 = e2.WindCnt2;
            e2 = e2.NextInAel; // ie get ready to calc WindCnt2
        }

        for (; e2 != e; e2 = e2!.NextInAel)
        {
            if (GetPolyType(e2!) == pt || IsOpen(e2!)) continue;

            if (_fillRule == FillRule.EvenOdd) e.WindCnt2 = e.WindCnt2 == 0 ? 1 : 0;
            else e.WindCnt2 += e2!.WindDx;
        }
    }

    private void SetWindCountForOpenPathEdge(Active e)
    {
        if (_fillRule == FillRule.EvenOdd)
        {
            int cnt1 = 0, cnt2 = 0;

            for (Active e2 = _actives!; e2 != e; e2 = e2.NextInAel!)
            {
                if (GetPolyType(e2) == PathType.Clip) cnt2++;
                else if (!IsOpen(e2)) cnt1++;
            }

            e.WindCnt = IsOdd(cnt1) ? 1 : 0;
            e.WindCnt2 = IsOdd(cnt2) ? 1 : 0;
            return;
        }

        for (Active e2 = _actives!; e2 != e; e2 = e2.NextInAel!)
        {
            if (GetPolyType(e2) == PathType.Clip) e.WindCnt2 += e2.WindDx;
            else if (!IsOpen(e2)) e.WindCnt += e2.WindDx;
        }
    }
}
