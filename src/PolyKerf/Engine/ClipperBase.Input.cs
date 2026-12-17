/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.h and .cpp, Clipper2 C++ 3.0 (7f9b3ac6)       *
*******************************************************************************/

using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <summary>The sweep behind <see cref="Clipper64"/> and <see cref="ClipperD"/>. An object may be used by one thread at
/// a time; separate objects don't share anything.</summary>
public abstract partial class ClipperBase
{
    private readonly struct LocMinSorter : ILess<LocalMinima>
    {
        public bool Less(in LocalMinima a, in LocalMinima b)
        {
            Point64 p1 = a.Vertex.Pt;
            Point64 p2 = b.Vertex.Pt;
            return p1.Y != p2.Y ? p1.Y > p2.Y : p1.X < p2.X;
        }
    }

    private ClipType _clipType = ClipType.NoClip;
    private FillRule _fillRule = FillRule.EvenOdd;
    private long _botY;

    // Every active edge's CurrX is already TopX(topY). Set by DoIntersections
    // and only valid for the DoTopOfScanbeam call that immediately follows it.
    private bool _currXAtTop;
    private bool _minimaListSorted;
    private bool _usingPolyTree;
    private readonly List<SweepBand> _sweepBands = [];
    private Active? _actives;
    private Active? _sel;
    private Active? _freeActives;
    private readonly List<LocalMinima> _minimaList = [];
    private int _currentLocMin;
    private readonly ScanlineHeap _scanlineList = new();
    private protected readonly List<OutRec> _outrecList = [];
    private bool _hasOpenPaths;
    private protected bool _succeeded = true;

    private protected ClipperBase()
    {
    }

    /// <summary>Whether vertices in the middle of a straight edge are kept. The default is true.</summary>
    public bool PreserveCollinear { get; set; } = true;

    /// <summary>Whether outer polygons are returned with a negative area and holes with a positive one, instead of the
    /// other way round.</summary>
    public bool ReverseSolution { get; set; }

    /// <summary>The number of edges up to which a ring is tested edge by edge instead of through an index. Tests change
    /// it to compare the two ways.</summary>
    internal int PipIndexThreshold { get; set; } = 64;

    /// <summary>Removes all paths, so that the object can be used for another operation.</summary>
    public void Clear()
    {
        CleanUp();
        _minimaList.Clear();
        _currentLocMin = 0;
        _minimaListSorted = false;
        _hasOpenPaths = false;
    }

    // unlike Clear, CleanUp keeps the added paths
    private protected void CleanUp()
    {
        _actives = null;
        _freeActives = null;
        _sel = null;
        _topEdges = null;
        _scanlineList.Clear();
        _intersectNodes.Clear();
        Array.Clear(_intersectSortBuffer);
        _selWindows.Clear();
        Array.Clear(_selOrder);
        _outrecList.Clear();
        _horzSegList.Clear();
        _horzJoinList.Clear();
        _sweepBands.Clear();
    }

    private void Reset()
    {
        if (!_minimaListSorted)
        {
            StableSort.Sort(_minimaList, new LocMinSorter()); // #594
            _minimaListSorted = true;
        }

        // the local minima aren't added to _scanlineList since they're already
        // sorted, instead PopScanline() merges them with _scanlineList
        _currentLocMin = 0;
        _actives = null;
        _sel = null;
        _succeeded = true;
    }

    private protected static void CheckOperation(ClipType clipType, FillRule fillRule)
    {
        if ((uint)clipType > (uint)ClipType.Xor)
            throw new ArgumentOutOfRangeException(nameof(clipType), clipType,
                "The operation isn't one of the defined values.");

        if ((uint)fillRule > (uint)FillRule.Negative)
            throw new ArgumentOutOfRangeException(nameof(fillRule), fillRule,
                "The fill rule isn't one of the defined values.");
    }

    private protected void AddPaths(Paths64 paths, PathType polyType, bool isOpen, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(paths, parameterName);

        foreach (Path64 path in paths) Geometry.CheckRange(path, parameterName);

        if (isOpen) _hasOpenPaths = true;

        _minimaListSorted = false;

        foreach (Path64 path in paths) AddPath(path, polyType, isOpen);
    }

    private void AddLocMin(Vertex vert, PathType polyType, bool isOpen)
    {
        // make sure the vertex is added only once
        if ((vert.Flags & VertexFlags.LocalMin) != 0) return;

        vert.Flags |= VertexFlags.LocalMin;
        _minimaList.Add(new LocalMinima(vert, polyType, isOpen));
    }

    // Every closed path (ie polygon) is made up of a series of vertices forming edge
    // 'bounds' that alternate between ascending bounds (containing edges going up
    // relative to the Y-axis) and descending bounds. 'Local Minima' refers to
    // vertices where ascending and descending bounds join at the bottom, and
    // 'Local Maxima' are where ascending and descending bounds join at the top.
    private void AddPath(Path64 path, PathType polyType, bool isOpen)
    {
        // create a circular double linked list of vertices
        Vertex? first = null, last = null;
        int cnt = 0;

        foreach (Point64 pt in path)
        {
            if (last is not null && last.Pt == pt) continue; // ie skips duplicates

            var vertex = new Vertex(pt);

            if (last is null)
            {
                first = vertex;
            }
            else
            {
                last.Next = vertex;
                vertex.Prev = last;
            }

            last = vertex;
            cnt++;
        }

        if (cnt < 2) return;

        Vertex v0 = first!;
        Vertex prevV = last!;

        if (!isOpen && prevV.Pt == v0.Pt) prevV = prevV.Prev;

        prevV.Next = v0;
        v0.Prev = prevV;

        if (cnt == 2 && !isOpen) return;

        // now find and assign local minima
        Vertex currV;
        bool goingUp;

        if (isOpen)
        {
            currV = v0.Next;

            while (currV != v0 && currV.Pt.Y == v0.Pt.Y) currV = currV.Next;

            goingUp = currV.Pt.Y <= v0.Pt.Y;

            if (goingUp)
            {
                v0.Flags = VertexFlags.OpenStart;
                AddLocMin(v0, polyType, true);
            }
            else
            {
                v0.Flags = VertexFlags.OpenStart | VertexFlags.LocalMax;
            }
        }
        else
        {
            prevV = v0.Prev;

            while (prevV != v0 && prevV.Pt.Y == v0.Pt.Y) prevV = prevV.Prev;

            if (prevV == v0) return; // only open paths can be completely flat

            goingUp = prevV.Pt.Y > v0.Pt.Y;
        }

        bool goingUp0 = goingUp;
        prevV = v0;
        currV = v0.Next;

        while (currV != v0)
        {
            if (currV.Pt.Y > prevV.Pt.Y && goingUp)
            {
                prevV.Flags |= VertexFlags.LocalMax;
                goingUp = false;
            }
            else if (currV.Pt.Y < prevV.Pt.Y && !goingUp)
            {
                goingUp = true;
                AddLocMin(prevV, polyType, isOpen);
            }

            prevV = currV;
            currV = currV.Next;
        }

        if (isOpen)
        {
            prevV.Flags |= VertexFlags.OpenEnd;

            if (goingUp) prevV.Flags |= VertexFlags.LocalMax;
            else AddLocMin(prevV, polyType, isOpen);
        }
        else if (goingUp != goingUp0)
        {
            if (goingUp0) AddLocMin(prevV, polyType, false);
            else prevV.Flags |= VertexFlags.LocalMax;
        }
    }

    private void InsertScanline(long y) => _scanlineList.Push(y);

    private bool PeekLocMinY(out long y)
    {
        if (_currentLocMin == _minimaList.Count)
        {
            y = 0;
            return false;
        }

        y = _minimaList[_currentLocMin].Vertex.Pt.Y;
        return true;
    }

    // A y that comes from a local minima isn't consumed here. It stays pending
    // until PopLocalMinima, so InsertLocalMinimaIntoAEL must run before the next pop.
    private bool PopScanline(out long y)
    {
        // the next scanline is the larger of the next local minima's y (local
        // minima are sorted by descending y) and the top of _scanlineList
        bool hasLocMin = PeekLocMinY(out y);

        if (_scanlineList.Count == 0) return hasLocMin;

        if (!hasLocMin || _scanlineList.Top > y) y = _scanlineList.Top;

        while (_scanlineList.Count > 0 && y == _scanlineList.Top) _scanlineList.Pop(); // Pop duplicates.

        return true;
    }

    private LocalMinima? PopLocalMinima(long y)
    {
        if (!PeekLocMinY(out long locMinY) || locMinY != y) return null;

        return _minimaList[_currentLocMin++];
    }
}
