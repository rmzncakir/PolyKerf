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

namespace PolyKerf;

// Turning the solution's rings into paths, and nesting them for a PolyTree.
public abstract partial class ClipperBase
{
    private static bool BuildPath64(OutPt? op, bool reverse, bool isOpen, Path64 path)
    {
        if (op is null || op.Next == op || (!isOpen && op.Next == op.Prev)) return false;

        if (!reverse) op = op.Next;

        path.Clear();
        path.EnsureCapacity(PointCount(op));
        Point64 lastPt = op.Pt;
        path.Add(lastPt);

        for (OutPt op2 = reverse ? op.Prev : op.Next; op2 != op; op2 = reverse ? op2.Prev : op2.Next)
        {
            if (op2.Pt == lastPt) continue;

            lastPt = op2.Pt;
            path.Add(lastPt);
        }

        return true;
    }

    private protected void BuildPaths64(Paths64 solutionClosed, Paths64 solutionOpen)
    {
        // nb: CleanCollinear can add to _outrecList, when it splits a polygon
        for (int i = 0; i < _outrecList.Count; i++)
        {
            OutRec outrec = _outrecList[i];

            if (outrec.Pts is null) continue;

            if (!outrec.IsOpen) CleanCollinear(outrec);

            var path = new Path64();

            // closed paths should always return a Positive orientation
            if (BuildPath64(outrec.Pts, ReverseSolution, outrec.IsOpen, path))
                (outrec.IsOpen ? solutionOpen : solutionClosed).Add(path);
        }
    }

    private protected void BuildTree(PolyPath polytree, Paths64 solutionOpen)
    {
        // nb: CheckBounds can add to _outrecList
        for (int i = 0; i < _outrecList.Count; i++)
        {
            OutRec outrec = _outrecList[i];

            if (outrec.Pts is null) continue;

            if (outrec.IsOpen)
            {
                var path = new Path64();

                if (BuildPath64(outrec.Pts, ReverseSolution, true, path)) solutionOpen.Add(path);
            }
            else if (CheckBounds(outrec))
            {
                RecursiveCheckOwners(outrec, polytree);
            }
        }
    }

    private bool CheckBounds(OutRec outrec)
    {
        if (outrec.Pts is null) return false;
        if (!outrec.Bounds.IsEmpty()) return true;

        CleanCollinear(outrec);

        if (!BuildPath64(outrec.Pts, ReverseSolution, false, outrec.Path)) return false;

        outrec.Bounds = Geometry.GetBounds(outrec.Path);
        return true;
    }

    private enum Step
    {
        Next,
        Real,
        Contains,
    }

    private struct SplitSearch(List<OutRec> splits)
    {
        public readonly List<OutRec> Splits = splits;
        public int Idx;
        public OutRec? Split;
        public Step Step;
    }

    // A split's own splits are searched before it is. A row of holes split off one after another chains them as deep
    // as the row is long, so the searches waiting on a nested one are kept on the heap
    private bool CheckSplitOwner(OutRec outrec, List<OutRec> splits, OutRec? skipOwner)
    {
        Stack<SplitSearch>? waiting = null;
        var s = new SplitSearch(splits);

        while (true)
        {
            if (s.Step == Step.Next)
            {
                // nb: use indexing in case 'splits' is modified inside this loop (#1029)
                if (s.Idx >= s.Splits.Count)
                {
                    if (waiting is null || waiting.Count == 0) return false;

                    s = waiting.Pop();
                    continue;
                }

                OutRec next = s.Splits[s.Idx];
                s.Split = next;
                s.Step = Step.Real;

                if (next.Pts is null && next.Splits is not null)
                {
                    if (next.RecursiveSplit == outrec)
                    {
                        s.Idx++;
                        s.Step = Step.Next;
                        continue;
                    }

                    next.RecursiveSplit = outrec; // emptied OutRecs can reference each other
                    (waiting ??= new Stack<SplitSearch>()).Push(s); // #942
                    s = new SplitSearch(next.Splits);
                    continue;
                }
            }

            if (s.Step == Step.Real)
            {
                OutRec? real = GetRealOutRec(s.Split);

                // a disposed split leads on to its source's owner, which is no piece of the source
                if (real is null || real == outrec || (s.Split!.IsDisposed && real == skipOwner) ||
                    real.RecursiveSplit == outrec)
                {
                    s.Idx++;
                    s.Step = Step.Next;
                    continue;
                }

                real.RecursiveSplit = outrec; // prevent infinite loops
                s.Split = real;
                s.Step = Step.Contains;

                if (real.Splits is not null)
                {
                    (waiting ??= new Stack<SplitSearch>()).Push(s);
                    s = new SplitSearch(real.Splits);
                    continue;
                }
            }

            OutRec split = s.Split!;
            s.Idx++;
            s.Step = Step.Next;

            if (!CheckBounds(split) || !split.Bounds.Contains(outrec.Bounds) ||
                !Path2ContainsPath1Indexed(outrec.Pts!, split, PipIndexThreshold))
            {
                continue;
            }

            if (!IsValidOwner(outrec, split)) // split is owned by outrec! (#957)
            {
                split.Owner = outrec.Owner;
                split.IsSweepRing = false;
            }

            outrec.Owner = split;
            return true;
        }
    }

    // A vertex near the boundary can change sides after rounding
    private static bool HasVertexClearlyOn(OutPt op1, OutPt op2, PointInPolygonResult side)
    {
        const long k = 2;
        OutPt op = op1;

        do
        {
            Point64 p = op.Pt;

            if (PointInOpPolygon(p, op2) == side &&
                PointInOpPolygon(new Point64(p.X - k, p.Y - k), op2) == side &&
                PointInOpPolygon(new Point64(p.X + k, p.Y - k), op2) == side &&
                PointInOpPolygon(new Point64(p.X - k, p.Y + k), op2) == side &&
                PointInOpPolygon(new Point64(p.X + k, p.Y + k), op2) == side)
            {
                return true;
            }

            op = op.Next;
        } while (op != op1);

        return false;
    }

    // Beyond 2^44 the sweep's rounding has nested rings where they don't lie. Only edges in the ring's band can share a
    // scanline with it, so input elsewhere can't change where the sweep closes it
    private bool IsInputSmall(OutRec outrec)
    {
        if (_sweepBands.Count == 0) FindSweepBands();

        int lo = 0, hi = _sweepBands.Count;

        while (lo < hi)
        {
            int mid = (lo + hi) / 2;

            if (outrec.Bounds.top < _sweepBands[mid].Top) hi = mid;
            else lo = mid + 1;
        }

        return lo > 0 && _sweepBands[lo - 1].IsSmall;
    }

    private void FindSweepBands()
    {
        const long limit = 1L << 44;

        foreach (LocalMinima lm in _minimaList)
        {
            Vertex v = lm.Vertex;
            var band = new SweepBand(v.Pt.Y, v.Pt.Y, true);

            do
            {
                band.Top = Math.Min(band.Top, v.Pt.Y);
                band.Bottom = Math.Max(band.Bottom, v.Pt.Y);
                band.IsSmall = band.IsSmall && Math.Abs(v.Pt.X) <= limit && Math.Abs(v.Pt.Y) <= limit;
                v = v.Next;
            } while ((v.Flags & VertexFlags.LocalMin) == 0);

            // the edge into the next minimum spans up to it
            band.Bottom = Math.Max(band.Bottom, v.Pt.Y);
            _sweepBands.Add(band);
        }

        // bands with the same top get merged, so their order doesn't matter
        _sweepBands.Sort(static (a, b) => a.Top.CompareTo(b.Top));
        int n = 0;

        foreach (SweepBand band in _sweepBands.ToArray())
        {
            if (n > 0 && band.Top <= _sweepBands[n - 1].Bottom)
            {
                SweepBand last = _sweepBands[n - 1];
                _sweepBands[n - 1] =
                    new SweepBand(last.Top, Math.Max(last.Bottom, band.Bottom), last.IsSmall && band.IsSmall);
            }
            else
            {
                _sweepBands[n++] = band;
            }
        }

        _sweepBands.RemoveRange(n, _sweepBands.Count - n);
    }

    // An unplaced sibling keeps its sweep owner, and one placed as the sweep has it holds the parent the sweep gives it,
    // so a sibling of the ring's sweep type adds no nesting level, and nor does a ring joined into its owner
    private static bool IsSweepSibling(OutRec owner, OutRec outrec) =>
        (owner.IsSweepRing && owner.IsSweepOuter == outrec.IsSweepOuter &&
         (owner.PolyPath is null || owner.NestsAsSweep)) || owner.IsJoined;

    // At a ring's close the region right of the previous hot edge is the ring's exterior, which settles containment
    // exactly where vertex tests can't, as when the rings overlap by under a unit (#15)
    private void CheckSweepOwner(OutRec outrec, OutRec sweepOwner, PolyPath polypath)
    {
        if (!sweepOwner.IsSweepRing) return;

        // an owner the sweep left unowned goes to the root unchanged, so it nests as the sweep has it before it's placed
        bool atRoot = sweepOwner.PolyPath is null && sweepOwner.Owner is null && CheckBounds(sweepOwner);

        if (!atRoot && (sweepOwner.PolyPath is null || !sweepOwner.NestsAsSweep)) return;

        bool inside = sweepOwner.IsSweepOuter != outrec.IsSweepOuter;
        OutRec? expected = inside ? sweepOwner : sweepOwner.Owner;

        if (outrec.Owner != expected)
        {
            if ((!inside && outrec.Owner != sweepOwner) || !IsInputSmall(outrec) ||
                HasVertexClearlyOn(outrec.Pts!, sweepOwner.Pts!,
                    inside ? PointInPolygonResult.IsOutside : PointInPolygonResult.IsInside))
            {
                return;
            }

            outrec.Owner = expected;

            // only an unowned sweep owner can still be unplaced here, and placing it climbs and nests no further
            if (expected is not null && expected.PolyPath is null) RecursiveCheckOwners(expected, polypath);
        }

        outrec.NestsAsSweep = true;
    }

    // a ring's owner search, held until its owner is in the tree
    private readonly record struct OwnerClimb(OutRec OutRec, OutRec? SweepOwner, OutRec? ChainEnd, bool SweepChain);

    private OwnerClimb ClimbOwners(OutRec outrec)
    {
        OutRec? sweepOwner = outrec.IsSweepRing ? outrec.Owner : null;

        while (sweepOwner is not null && sweepOwner.IsJoined) sweepOwner = sweepOwner.Owner;

        bool sweepChain = outrec.IsSweepRing;
        OutRec? chainEnd = null;

        // a disposed split leads past its source to the source's owner, which the search then skips. Once the ring lies in
        // an owner's bounds but not inside it, they may overlap by under a unit, and from there a disposed split counts as
        // before
        bool skipDisposed = true;

        // a twist's owner was checked when it was kept, and its corners on the owner's boundary leave containment ambiguous
        while (outrec.Owner is not null && !outrec.IsTwist)
        {
            OutRec owner = outrec.Owner;

            if (owner.Splits is not null &&
                CheckSplitOwner(outrec, owner.Splits, skipDisposed ? GetRealOutRec(owner.Owner) : null))
            {
                break;
            }

            if (owner.Pts is not null && CheckBounds(owner) && owner.Bounds.Contains(outrec.Bounds))
            {
                if (Path2ContainsPath1Indexed(outrec.Pts!, owner, PipIndexThreshold))
                {
                    chainEnd = owner;
                    break;
                }

                skipDisposed = false;
            }

            sweepChain = sweepChain && IsSweepSibling(owner, outrec);
            outrec.Owner = owner.Owner;
        }

        return new OwnerClimb(outrec, sweepOwner, chainEnd, sweepChain);
    }

    private void PlaceOutRec(in OwnerClimb climb, PolyPath polypath)
    {
        OutRec outrec = climb.OutRec;
        OutRec? sweepOwner = climb.SweepOwner;
        OutRec? chainEnd = climb.ChainEnd;

        // the chain ends at the root or inside a ring of the other type, as the sweep has it if that ring nests so
        outrec.NestsAsSweep = climb.SweepChain && (outrec.Owner is null || (outrec.Owner == chainEnd &&
            chainEnd.IsSweepRing && chainEnd.IsSweepOuter != outrec.IsSweepOuter && chainEnd.NestsAsSweep));

        // past same-type siblings, the ring the climb accepts is the one the sweep puts the ring beside
        if (climb.SweepChain && chainEnd is not null && chainEnd.IsSweepRing &&
            chainEnd.IsSweepOuter == outrec.IsSweepOuter)
        {
            sweepOwner = chainEnd;
        }

        if (sweepOwner is not null) CheckSweepOwner(outrec, sweepOwner, polypath);

        outrec.PolyPath = (outrec.Owner is null ? polypath : outrec.Owner.PolyPath!).AddChild(outrec.Path);
    }

    private void RecursiveCheckOwners(OutRec outrec, PolyPath polypath)
    {
        // pre-condition: outrec will have valid bounds
        // post-condition: if a valid path, outrec will have a polypath
        if (outrec.PolyPath is not null || outrec.Bounds.IsEmpty()) return;

        OwnerClimb climb = ClimbOwners(outrec);

        if (outrec.Owner is not null && outrec.Owner.PolyPath is null) PlaceOwners(outrec.Owner, polypath);

        PlaceOutRec(climb, polypath);
    }

    private void PlaceOwners(OutRec owner, PolyPath polypath)
    {
        // An owner is placed before the rings inside it, so the climbs of owners not yet placed come first, then their
        // placements from the outermost in. That chain is as long as the input nests deep, so it's kept on the heap
        var owners = new Stack<OwnerClimb>();

        for (OutRec? o = owner; o is not null && o.PolyPath is null && !o.Bounds.IsEmpty(); o = o.Owner)
            owners.Push(ClimbOwners(o));

        while (owners.Count > 0) PlaceOutRec(owners.Pop(), polypath);
    }
}
