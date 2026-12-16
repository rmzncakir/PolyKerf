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

/// <summary>A static R-tree, packed by sorting the boxes into tiles. Tiling by rank rather than by coordinate keeps it
/// balanced however the boxes cluster.</summary>
/// <remarks>Boxes can be marked active, and each node counts its active boxes, so a query for active boxes skips whole
/// subtrees of the others.</remarks>
internal sealed class BoundsTree
{
    private const int NodeSize = 16;

    // Node i covers the items from i * NodeSize on, which index the nodes of the level below, or the boxes. Parents maps
    // each of those to the node covering it.
    private readonly record struct Level(int[] Items, int[] Parents, Rect64[] Bounds, int[] ActiveCounts);

    private readonly Rect64[] _boxes;
    private readonly bool[] _isActive;
    private readonly List<Level> _levels = [];

    public BoundsTree(Rect64[] boxes)
    {
        _boxes = boxes;
        _isActive = new bool[boxes.Length];
        Rect64[] rects = boxes;

        while (rects.Length > 0)
        {
            int[] items = TileOrder(rects);
            var parents = new int[rects.Length];
            var bounds = new Rect64[(rects.Length + NodeSize - 1) / NodeSize];
            Array.Fill(bounds, Rect64.Invalid);

            for (int i = 0; i < items.Length; i++)
            {
                Rect64 r = rects[items[i]];
                ref Rect64 node = ref bounds[i / NodeSize];
                node.left = Math.Min(node.left, r.left);
                node.top = Math.Min(node.top, r.top);
                node.right = Math.Max(node.right, r.right);
                node.bottom = Math.Max(node.bottom, r.bottom);
                parents[items[i]] = i / NodeSize;
            }

            _levels.Add(new Level(items, parents, bounds, new int[bounds.Length]));

            if (bounds.Length == 1) break;

            rects = bounds;
        }
    }

    public void SetActive(int box, bool isActive)
    {
        if (_isActive[box] == isActive) return;

        _isActive[box] = isActive;
        int item = box;

        foreach (Level level in _levels)
        {
            item = level.Parents[item];
            level.ActiveCounts[item] += isActive ? 1 : -1;
        }
    }

    /// <summary>Returns the index of every box around another one.</summary>
    public IEnumerable<int> Around(Rect64 box) => Query(r => r.Contains(box), false);

    /// <summary>Returns the index of every active box that touches another one.</summary>
    public IEnumerable<int> ActiveTouching(Rect64 box) => Query(r => r.Intersects(box), true);

    // meets must also hold for every box enclosing one that it holds for
    private IEnumerable<int> Query(Func<Rect64, bool> meets, bool activeOnly)
    {
        if (_levels.Count == 0) yield break;

        var stack = new Stack<(int Level, int Node)>();
        stack.Push((_levels.Count - 1, 0));

        while (stack.TryPop(out (int Level, int Node) next))
        {
            Level level = _levels[next.Level];

            if ((activeOnly && level.ActiveCounts[next.Node] == 0) || !meets(level.Bounds[next.Node])) continue;

            int first = next.Node * NodeSize;
            int last = Math.Min(first + NodeSize, level.Items.Length);

            for (int i = first; i < last; i++)
            {
                int item = level.Items[i];

                if (next.Level > 0) stack.Push((next.Level - 1, item));
                else if ((!activeOnly || _isActive[item]) && meets(_boxes[item])) yield return item;
            }
        }
    }

    // sorts by x into vertical slices about as many as there are tiles per slice, then by y
    private static int[] TileOrder(Rect64[] rects)
    {
        var order = new int[rects.Length];
        var midX = new double[rects.Length];

        for (int i = 0; i < rects.Length; i++)
        {
            order[i] = i;
            midX[i] = rects[i].left / 2.0 + rects[i].right / 2.0;
        }

        Array.Sort(midX, order);
        int tiles = (rects.Length + NodeSize - 1) / NodeSize;
        int slices = (int)Math.Ceiling(Math.Sqrt(tiles));
        int sliceLen = (tiles + slices - 1) / slices * NodeSize;
        var byY = Comparer<int>.Create((a, b) => MidY(rects[a]).CompareTo(MidY(rects[b])));

        for (int first = 0; first < order.Length; first += sliceLen)
            Array.Sort(order, first, Math.Min(sliceLen, order.Length - first), byY);

        return order;

        static double MidY(Rect64 r) => r.top / 2.0 + r.bottom / 2.0;
    }
}
