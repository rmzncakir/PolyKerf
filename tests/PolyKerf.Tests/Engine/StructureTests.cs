using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PolyKerf.Tests.Engine;

/// <summary>The engine's own sort, heap and point index, each against a simple equivalent.</summary>
public class StructureTests
{
    private readonly Random _random = new(20261217);

    [Fact]
    public void Sort_keeps_equal_items_in_order()
    {
        for (int length = 0; length < 300; length++)
        {
            List<(int Key, int Position)> items =
                Enumerable.Range(0, length).Select(i => (_random.Next(1 + length / 4), i)).ToList();
            var expected = items.OrderBy(item => item.Key).ToList(); // OrderBy is stable

            StableSort.Sort(items, new ByKey());

            Assert.Equal(expected, items);
        }
    }

    [Fact]
    public void Heap_returns_the_largest_first()
    {
        var heap = new ScanlineHeap();

        for (int round = 0; round < 100; round++)
        {
            var expected = new List<long>();

            for (int step = 0; step < 300; step++)
            {
                if (expected.Count == 0 || _random.Next(5) < 3)
                {
                    long y = _random.Next(50) == 0 ? long.MinValue / 2 : _random.Next(-40, 40);
                    heap.Push(y);
                    expected.Add(y);
                }
                else
                {
                    heap.Pop();
                    expected.Remove(expected.Max());
                }

                Assert.Equal(expected.Count, heap.Count);

                if (expected.Count > 0) Assert.Equal(expected.Max(), heap.Top);
            }

            heap.Clear();
        }
    }

    [Fact]
    public void Index_places_points_as_a_walk_around_the_ring_does()
    {
        for (int round = 0; round < 400; round++)
        {
            int size = 3 + _random.Next(120), grid = 4 + _random.Next(60);
            long offset = round % 4 == 0 ? Geometry.MaxCoord - 200 : 0;
            var path = new Path64(Enumerable.Range(0, size)
                .Select(_ => new Point64(offset + _random.Next(grid), _random.Next(grid) - offset)));
            OutPt ring = Ring(path);
            var index = new StripeIndex(ring);

            for (long x = -1; x <= grid; x++)
            for (long y = -1; y <= grid; y++)
            {
                var pt = new Point64(offset + x, y - offset);
                Assert.Equal(Geometry.PointInPolygon(pt, path), index.PointInPolygon(pt));
            }
        }
    }

    private static OutPt Ring(Path64 path)
    {
        var outrec = new OutRec(0);
        OutPt[] ops = path.Select(pt => new OutPt(pt, outrec)).ToArray();

        for (int i = 0; i < ops.Length; i++)
        {
            ops[i].Next = ops[(i + 1) % ops.Length];
            ops[i].Prev = ops[(i + ops.Length - 1) % ops.Length];
        }

        return ops[0];
    }

    private readonly struct ByKey : ILess<(int Key, int Position)>
    {
        public bool Less(in (int Key, int Position) a, in (int Key, int Position) b) => a.Key < b.Key;
    }
}
