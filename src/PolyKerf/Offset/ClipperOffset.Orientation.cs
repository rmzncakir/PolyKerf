/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.offset.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System;
using System.Collections.Generic;

namespace PolyKerf;

// Working out which side of each polygon is filled.
public sealed partial class ClipperOffset
{
    private readonly record struct PathRef(UInt128 Size, int GroupIdx, int PathIdx, bool IsLargest);

    // the largest path first, and a group's own largest path first among equals
    private readonly struct SizeSorter(List<PathRef> paths) : ILess<int>
    {
        public bool Less(in int a, in int b)
        {
            PathRef pa = paths[a], pb = paths[b];
            return pa.Size != pb.Size ? pa.Size > pb.Size : pa.IsLargest && !pb.IsLargest;
        }
    }

    // a group's outers share the orientation of its largest closed path, which a hole touching
    // its outer or a stray sliver left by clipping can't outweigh. Flagging groups as 'reversed'
    // (negating delta etc.) is much more efficient than reversing every path.
    private void SetGroupOrientations()
    {
        var paths = new List<PathRef>();
        bool hasCcw = false, hasCw = false, hasHoles = false;

        for (int i = 0; i < _groups.Count; i++)
        {
            OffsetGroup g = _groups[i];
            g.IsReversed = g.OuterSign < 0;
            g.Strays = null;
            hasCcw |= g.OuterSign > 0;
            hasCw |= g.OuterSign < 0;

            for (int j = 0; j < g.Areas.Count; j++)
            {
                if (g.Areas[j].Sign == 0) continue;

                hasHoles |= g.Areas[j].Sign != g.OuterSign;
                paths.Add(new PathRef(g.Areas[j].TwiceMagnitude, i, j, j == g.OuterIdx));
            }
        }

        // only a group wound against another can hold that group's holes
        bool isMixed = hasCcw && hasCw;

        if (isMixed || hasHoles) new Nesting(_groups, paths).Settle(isMixed);
    }

    /// <summary>Finds the groups that are another group's holes, and the holes that no outer encloses.</summary>
    private sealed class Nesting
    {
        private readonly List<OffsetGroup> _groups;
        private readonly List<PathRef> _paths;
        private readonly Rect64[] _bounds;
        private readonly StripeIndex?[] _indexes;
        private readonly int[] _firstOfGroup;
        private readonly int[] _largestOfGroup;
        private BoundsTree? _tree;

        public Nesting(List<OffsetGroup> groups, List<PathRef> paths)
        {
            _groups = groups;
            _paths = paths;
            _bounds = new Rect64[paths.Count];
            _indexes = new StripeIndex?[paths.Count];
            _firstOfGroup = new int[groups.Count];
            _largestOfGroup = new int[groups.Count];

            for (int i = 0; i < paths.Count; i++)
            {
                int group = paths[i].GroupIdx;
                _bounds[i] = Geometry.GetBounds(PathOf(i));

                if (i == 0 || paths[i - 1].GroupIdx != group) _firstOfGroup[group] = i;
                if (paths[i].IsLargest) _largestOfGroup[group] = i;
            }
        }

        // the outers are active, so a hole looking for one skips the holes around it. Holes inside
        // their own group's outer don't need the tree at all.
        private BoundsTree Tree
        {
            get
            {
                if (_tree is null)
                {
                    _tree = new BoundsTree(_bounds);

                    for (int i = 0; i < _paths.Count; i++) _tree.SetActive(i, IsOuter(i));
                }

                return _tree;
            }
        }

        // A group wound against another holds that group's holes when its largest path lies inside one
        // of that group's outers, and the innermost enclosing path decides, so a group inside another
        // group's hole stays an island. A hole that no outer at least as large encloses is stray and
        // contributes nothing, since offsetting it alone would leave the loops its concave joins add.
        // Each decision depends only on paths at least as large, so settling from the largest path down,
        // with a group's own largest path first among equals, settles everything in one pass whatever
        // the AddPaths order. Without mixed orientations no group turns into holes, so any order will do.
        public void Settle(bool isMixed)
        {
            var order = new List<int>(_paths.Count);

            for (int i = 0; i < _paths.Count; i++) order.Add(i);

            if (isMixed) StableSort.Sort(order, new SizeSorter(_paths));

            foreach (int k in order)
            {
                OffsetGroup g = _groups[_paths[k].GroupIdx];

                if (_paths[k].IsLargest)
                {
                    if (isMixed && IsHoleOfAnotherGroup(k)) Reverse(_paths[k].GroupIdx);
                }
                else if (!IsOuter(k) && !IsEnclosed(k))
                {
                    g.Strays ??= new bool[g.PathsIn.Count];
                    g.Strays[_paths[k].PathIdx] = true;
                }
            }
        }

        private Path64 PathOf(int i) => _groups[_paths[i].GroupIdx].PathsIn[_paths[i].PathIdx];

        private int SignOf(int i) => _groups[_paths[i].GroupIdx].Areas[_paths[i].PathIdx].Sign;

        private bool IsOuter(int i) => SignOf(i) < 0 == _groups[_paths[i].GroupIdx].IsReversed;

        private void Reverse(int groupIdx)
        {
            _groups[groupIdx].IsReversed = !_groups[groupIdx].IsReversed;

            for (int i = _firstOfGroup[groupIdx]; i < _paths.Count && _paths[i].GroupIdx == groupIdx; i++)
                Tree.SetActive(i, IsOuter(i));
        }

        private bool IsHoleOfAnotherGroup(int k)
        {
            PathRef path = _paths[k];
            int sign = SignOf(k);
            var enclosers = new List<int>();

            foreach (int i in Tree.Around(_bounds[k]))
            {
                if (_paths[i].GroupIdx != path.GroupIdx && _paths[i].Size > path.Size &&
                    !_groups[_paths[i].GroupIdx].IsStray(_paths[i].PathIdx))
                {
                    enclosers.Add(i);
                }
            }

            enclosers.Sort((a, b) => _paths[a].Size.CompareTo(_paths[b].Size));
            UInt128? innermost = null;

            foreach (int i in enclosers)
            {
                if (innermost is { } size && _paths[i].Size > size) break;
                if (!IsInside(PathOf(k), i)) continue;

                innermost = _paths[i].Size;

                // the enclosing path must be one of its group's outers, wound against this group
                if (IsOuter(i) && SignOf(i) != sign) return true;
            }

            return false;
        }

        // a hole with a vertex inside an outer counts as enclosed, so one poking out still cuts it
        private bool IsEnclosed(int k)
        {
            Path64 path = PathOf(k);
            int ownOuter = _largestOfGroup[_paths[k].GroupIdx];

            if (IsOuter(ownOuter) && HasVertexInside(path, ownOuter)) return true;

            foreach (int i in Tree.ActiveTouching(_bounds[k]))
                if (_paths[i].Size >= _paths[k].Size && HasVertexInside(path, i)) return true;

            return false;
        }

        // true when path lies inside a container, judged by the first of its vertices that
        // isn't on the container's edge. A path touching it at every vertex counts as inside.
        private bool IsInside(Path64 path, int container)
        {
            foreach (Point64 pt in path)
            {
                PointInPolygonResult pip = Locate(pt, container);

                if (pip != PointInPolygonResult.IsOn) return pip == PointInPolygonResult.IsInside;
            }

            return true;
        }

        // true when any vertex of path is inside a container, or all of them are on its edge
        private bool HasVertexInside(Path64 path, int container)
        {
            bool allOn = true;

            foreach (Point64 pt in path)
            {
                PointInPolygonResult pip = Locate(pt, container);

                if (pip == PointInPolygonResult.IsInside) return true;

                allOn &= pip == PointInPolygonResult.IsOn;
            }

            return allOn;
        }

        // a large polygon gets an index on its first use, since many small paths may be tested against it
        private PointInPolygonResult Locate(Point64 pt, int container)
        {
            Path64 polygon = PathOf(container);

            if (polygon.Count < 64) return Geometry.PointInPolygon(pt, polygon);

            StripeIndex index = _indexes[container] ??= new StripeIndex(polygon);
            return index.IsEmpty ? Geometry.PointInPolygon(pt, polygon) : index.PointInPolygon(pt);
        }
    }
}
