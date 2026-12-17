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

            // a ring that spans nearly all coordinates, where the stripes are very tall
            long step = round % 4 == 1 ? Geometry.MaxCoord / 64 : 1;
            var path = new Path64(Enumerable.Range(0, size)
                .Select(_ => new Point64(offset + step * _random.Next(grid), step * _random.Next(grid) - offset)));
            OutPt ring = Ring(path);
            var index = new StripeIndex(ring);
            var pathIndex = new StripeIndex(path);

            for (long x = -1; x <= grid; x++)
            for (long y = -1; y <= grid; y++)
            {
                var pt = new Point64(offset + step * x, step * y - offset);
                PointInPolygonResult expected = Geometry.PointInPolygon(pt, path);
                Assert.Equal(expected, index.PointInPolygon(pt));
                Assert.Equal(expected, pathIndex.PointInPolygon(pt));
            }
        }
    }

    [Fact]
    public void Index_declines_rings_it_does_not_help_with()
    {
        // brute force calls every point outside a flat ring, even one on it
        Path64 flat = [new(0, 5), new(10, 5), new(20, 5)];

        Assert.True(new StripeIndex(flat).IsEmpty);
        Assert.True(new StripeIndex(Ring(flat)).IsEmpty);
        Assert.Equal(PointInPolygonResult.IsOutside, Geometry.PointInPolygon(new Point64(10, 5), flat));

        // each edge of a comb crosses every stripe
        var comb = new Path64();

        for (int i = 0; i < 200; i++) comb.Add(new Point64(i * 10, i % 2 == 0 ? 0 : 1000));

        Assert.True(new StripeIndex(comb).IsEmpty);
        Assert.True(new StripeIndex(Ring(comb)).IsEmpty);

        // fewer than three points
        Path64 line = [new(0, 0), new(5, 5)];

        Assert.True(new StripeIndex(line).IsEmpty);
        Assert.True(new StripeIndex(Ring(line)).IsEmpty);
        Assert.True(new StripeIndex((OutPt?)null).IsEmpty);
        Assert.Equal(PointInPolygonResult.IsOutside, new StripeIndex(line).PointInPolygon(new Point64(1, 1)));
    }

    [Fact]
    public void Tree_finds_the_boxes_a_scan_finds()
    {
        for (int round = 0; round < 60; round++)
        {
            var boxes = new Rect64[_random.Next(1200)];

            for (int i = 0; i < boxes.Length; i++)
            {
                long x = _random.Next(300), y = _random.Next(300);
                boxes[i] = new Rect64(x, y, x + _random.Next(60), y + _random.Next(60));
            }

            var tree = new BoundsTree(boxes);
            var active = new HashSet<int>();

            for (int query = 0; query < 30; query++)
            {
                for (int i = 0; i < boxes.Length; i++)
                {
                    if (_random.Next(4) != 0) continue;

                    bool isActive = _random.Next(2) == 0;
                    tree.SetActive(i, isActive);

                    if (isActive) active.Add(i);
                    else active.Remove(i);
                }

                long left = _random.Next(300), top = _random.Next(300);
                var box = new Rect64(left, top, left + _random.Next(20), top + _random.Next(20));

                Assert.Equal(Enumerable.Range(0, boxes.Length).Where(i => boxes[i].Contains(box)), tree.Around(box).Order());
                Assert.Equal(active.Where(i => boxes[i].Intersects(box)).Order(), tree.ActiveTouching(box).Order());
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
