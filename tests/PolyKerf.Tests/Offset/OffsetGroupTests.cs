using System;
using System.Collections.Generic;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Offset;

// The cases from Clipper2 (commit 7f9b3ac6) are copyright Angus Johnson, under the Boost Software License 1.0.
/// <summary>Which side of each polygon is filled, and paths without an area. Most cases come from Clipper2's tests
/// TestOffsetOrientation.cpp and TestOffsets.cpp. Each offset is also compared with the C++ original, if it's
/// there.</summary>
public class OffsetGroupTests
{
    private static readonly Path64 Line = [new(500, 500), new(600, 500)];
    private static readonly Path64 Point = [new(500, 500)];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Solution_is_wound_positively_unless_reversed(bool reverse)
    {
        Path64 hole = [new(20, 220), new(280, 220), new(280, 280), new(20, 280)];
        Path64 outer = [new(0, 200), new(0, 300), new(300, 300), new(300, 200)];

        Paths64 solution = Offset([[hole, outer]], 5, JoinType.Round, reverse: reverse);

        Assert.Equal(2, solution.Count);
        Assert.Equal(reverse, Geometry.Area(solution.MaxBy(p => Math.Abs(Geometry.Area(p)))!) < 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Group_of_a_hole_takes_its_side_from_the_outer_around_it(bool mirror)
    {
        Path64 outer = Square(0, 0, 300, mirror), hole = Square(100, 100, 100, !mirror);

        Assert.Equal((320 * 320) - (80 * 80), Geometry.Area(Offset([[outer], [hole]], 10)));
        Assert.Equal((320 * 320) - (80 * 80), Geometry.Area(Offset([[hole], [outer]], 10)));
    }

    [Fact]
    public void Group_wound_against_another_is_an_outer_unless_it_lies_inside()
    {
        Path64 outer = Square(0, 0, 1000), disjoint = Square(2000, 0, 100, true), hole = Square(400, 400, 200, true);

        foreach (bool outerFirst in new[] { true, false })
        {
            double[] Areas(Path64 other, double delta) =>
                SortedAreas(Offset(outerFirst ? [[outer], [other]] : [[other], [outer]], delta, JoinType.Round));

            Assert.Equal([14308, 1040308], Areas(disjoint, 10));
            Assert.Equal([6400, 960400], Areas(disjoint, -10));
            Assert.Equal([-32400, 1040308], Areas(hole, 10));
            Assert.Equal([-48308, 960400], Areas(hole, -10));
        }
    }

    [Fact]
    public void Group_inside_another_groups_hole_is_an_island()
    {
        Path64 outer = Square(0, 0, 1000), hole = Square(200, 200, 500, true), island = Square(300, 300, 100);
        Path64[][] orders =
        [
            [outer, hole, island], [outer, island, hole], [hole, outer, island], [hole, island, outer],
            [island, outer, hole], [island, hole, outer],
        ];

        foreach (Path64[] order in orders)
        {
            Paths64 solution = Offset([.. order.Select(path => new Paths64 { path })], 10, JoinType.Round);
            Assert.Equal([-230400, 14308, 1040308], SortedAreas(solution));
        }
    }

    [Fact]
    public void Separate_groups_behave_like_one()
    {
        Path64 outer = Square(0, 0, 1000), ringHole = Square(500, 500, 400, true), island = Square(600, 600, 100);
        Path64 touching = Square(0, 400, 200, true), hole = Square(100, 100, 100, true);
        Path64 inscribed = [new(0, 500), new(500, 1000), new(1000, 500), new(500, 0)];
        Path64 frame = Square(-500, -500, 2000), frameHole = Square(0, 0, 1000, true);

        void Check(List<Paths64> groups) => Assert.Equal(
            SortedAreas(Offset([[.. groups.SelectMany(g => g).OrderByDescending(p => Math.Abs(Geometry.Area(p)))]], 10, JoinType.Round)),
            SortedAreas(Offset(groups, 10, JoinType.Round)));

        Check([[touching], [outer]]);
        Check([[inscribed], [outer]]);
        Check([[island], [hole], [outer, ringHole]]);

        // the hole lies in an outer and in another group's hole of the same area, and the outer decides
        Check([[hole], [outer], [frame, frameHole]]);
        Check([[hole], [frame, frameHole], [outer]]);
    }

    [Fact]
    public void Outer_with_many_vertices_is_searched_through_an_index()
    {
        Path64 corners = [new(0, 0), new(1000, 0), new(1000, 400), new(400, 400), new(400, 1000), new(0, 1000)];
        Path64 shape = [];

        for (int i = 0; i < corners.Count; i++)
        {
            Point64 a = corners[i], b = corners[(i + 1) % corners.Count];
            long steps = (Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y)) / 50;

            for (long k = 0; k < steps; k++)
                shape.Add(new Point64(a.X + ((b.X - a.X) * k / steps), a.Y + ((b.Y - a.Y) * k / steps)));
        }

        Assert.InRange(shape.Count, 64, int.MaxValue);
        Path64 inArm = Square(100, 100, 100, true), touching = Square(0, 500, 100, true);

        foreach (double delta in new[] { 10.0, -10.0 })
        {
            // the last one is only within the bounds
            Assert.Equal(SortedAreas(Offset([[shape, inArm, touching, Square(600, 600, 100)]], delta, JoinType.Round)),
                SortedAreas(Offset([[Square(600, 600, 100, true)], [inArm], [touching], [shape]], delta, JoinType.Round)));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hole_that_no_outer_encloses_adds_nothing(bool mirror)
    {
        Path64 outer = Square(0, 0, 100, mirror), stray = Square(500, 500, 50, !mirror);

        foreach (JoinType join in new[] { JoinType.Miter, JoinType.Round })
        foreach (double delta in new[] { 10.0, -10.0, 0.0, 60.0 })
            AssertSame(Offset([[outer]], delta, join), Offset([[outer, stray]], delta, join));

        // not even around another group's island
        Path64 farOuter = Square(0, 0, 1000, mirror), island = Square(2100, 100, 50, mirror);
        AssertSame(Offset([[farOuter, island]], 10, JoinType.Round),
            Offset([[island], [farOuter, Square(2000, 0, 300, !mirror)]], 10, JoinType.Round));

        // but one that pokes out of its outer still cuts it
        Assert.InRange(Geometry.Area(Offset([[outer, Square(80, 40, 40, !mirror)]], 10)), 1, (120 * 120) - 1);
    }

    [Fact]
    public void Stray_hole_does_not_decide_about_other_groups()
    {
        Path64 far = Square(5000, 5000, 10000), middle = Square(0, 0, 1000), hole = Square(450, 450, 100, true);
        Path64 strip = [new(-100, 600), new(1100, 600), new(1100, 400), new(-100, 400)];

        foreach (double delta in new[] { 0.0, 10.0, -10.0 })
            AssertSame(Offset([[far], [middle], [hole]], delta), Offset([[far, strip], [middle], [hole]], delta));
    }

    [Fact]
    public void Chain_of_stray_holes_settles_however_long_it_is()
    {
        Path64 far = Square(-300_000_000, -50_000_000, 100_000_000);
        List<Paths64> with = [[far]], without = [[far]];
        int stripGroup = 0;
        long size = 10_000_000;

        for (long i = 1; i <= 6; i++, size /= 10)
        {
            long x = i * 300_000_000, dx = size * 6 / 10, dy = size / 10;
            Path64 small = Square(x - (size / 20), -size / 20, size / 10, true), middle = Square(x - (size / 2), -size / 2, size);

            // the strip is in the group of the previous small square, and stray once that is known to be a hole
            with[stripGroup].Add([new(x - dx, dy), new(x + dx, dy), new(x + dx, -dy), new(x - dx, -dy)]);
            stripGroup = with.Count;
            with.AddRange([[small], [middle]]);
            without.AddRange([[small], [middle]]);
        }

        foreach (double delta in new[] { 0.0, 10.0, -10.0 })
            AssertSame(Offset(without, delta), Offset(with, delta));
    }

    [Fact]
    public void Sizes_are_compared_exactly()
    {
        Path64 far = Square(-300_000_000, -300_000_000, 200_000_000);
        Path64 outer =
        [
            new(7786030, 124989629), new(13919251, 42104456), new(167208900, 68570499), new(199121929, 96243643),
            new(185340413, 198615010), new(66854563, 174207781),
        ];
        Path64 coincident = [.. outer.AsEnumerable().Reverse()], small = Square(-1_000_000, -1_000_000, 100_000);

        // a thin outer and a thin hole strictly inside it, whose areas are exactly 36 and 16
        Path64 thinOuter = [new(-310414360, -251832566), new(13677104, 72258904), new(337768562, 396350368), new(13677098, 72258898)];
        Path64 thinHole = [new(13677099, 72258899), new(229738075, 288319879), new(13677103, 72258903), new(-202383873, -143802077)];

        foreach (double delta in new[] { 0.0, 10.0, -10.0 })
        {
            AssertSame(Offset([[far], [outer, coincident]], delta), Offset([[far, outer, coincident]], delta));
            AssertSame(Offset([[small], [thinOuter, thinHole]], delta), Offset([[small, thinOuter, thinHole]], delta));
        }
    }

    [Fact]
    public void Largest_path_of_a_group_is_settled_before_others_of_its_size()
    {
        // b starts inside the outer and pokes out into its notch, and so it's the outer's hole. The hole in the first
        // group has the same area and has a vertex in b only, so it's stray, and the small square it covers stays.
        Path64 outer = [new(0, 0), new(200, 0), new(200, 30), new(100, 30), new(100, 100), new(0, 100)];
        Path64 b = [new(90, 40), new(90, 60), new(110, 60), new(110, 40)];
        Path64 hole = Square(105, 45, 20, true), small = Square(112, 50, 6);

        Paths64 solution = Offset([[Square(1000, 0, 200), hole, small], [b], [outer]], 0);

        Assert.Contains(solution, path => Geometry.Area(path) == 36);
    }

    [Fact]
    public void Paths_without_an_area_grow_but_do_not_shrink()
    {
        Assert.Equal(400, Geometry.Area(Offset([[Point]], 10)));
        Assert.Equal(2400, Geometry.Area(Offset([[Line]], 10)));
        Assert.Empty(Offset([[Point]], -10));
        Assert.Empty(Offset([[Line]], -10));

        // open paths have the same width whatever the sign
        Assert.Equal(400, Geometry.Area(Offset([[Point]], -10, end: EndType.Square)));
        Assert.Equal(2400, Geometry.Area(Offset([[Line]], -10, end: EndType.Square)));

        // the other groups and paths aren't affected, whichever way they're wound
        foreach (bool clockwise in new[] { false, true })
        {
            Path64 square = Square(0, 0, 100, clockwise);

            Assert.Equal((120 * 120) + 400, Geometry.Area(Offset([[square, Point]], 10)));
            Assert.Equal(80 * 80, Geometry.Area(Offset([[square, Point]], -10)));
            Assert.Equal(80 * 80, Geometry.Area(Offset([[Line], [square]], -10)));
            Assert.Equal(80 * 80, Geometry.Area(Offset([[square, [new(30, 50), new(70, 50)]]], -10)));
            Assert.Equal(120 * 120, Geometry.Area(Offset([[[]], [square]], 10)));
        }

        // this hole's area rounds to zero in double, but it isn't flat
        Path64 outer = [new(-100, 999999900), new(10000101, 999999900), new(10000101, 1010000100), new(-100, 1010000100)];
        Path64 hole = [new(10000001, 1010000000), new(10000000, 1009999999), new(0, 1000000000)];
        Assert.Equal(2, Offset([[outer, hole]], -10).Count);
    }

    [Theory]
    [InlineData(EndType.Joined)]
    [InlineData(EndType.Butt)]
    [InlineData(EndType.Square)]
    [InlineData(EndType.Round)]
    public void Open_path_without_a_width_is_dropped(EndType end)
    {
        Path64 open = [new(200, 0), new(300, 0), new(300, 100)];

        Assert.Empty(Offset([[open]], 0.3, end: end));
        Assert.Empty(Offset([[open]], 0, end: end));
        AssertSame(Offset([[open]], 10, end: end), Offset([[[], open]], 10, end: end));
    }

    [Fact]
    public void Two_point_closed_line_does_not_change_the_paths_after_it()
    {
        Path64 two = [new(0, 0), new(100, 0)], three = [new(0, 1000), new(500, 1000), new(500, 1500)];

        Assert.Equal(73268.5, Geometry.Area(Offset([[three, two]], 20, end: EndType.Joined)));
        Assert.Equal(73268.5, Geometry.Area(Offset([[two, three]], 20, end: EndType.Joined)));
    }

    [Fact]
    public void Needle_shrunk_far_past_its_width_leaves_nothing()
    {
        Paths64 needle = [[new(0, 0), new(100, 0), new(50, 1)]];

        Assert.Empty(Offset([needle], -10000, JoinType.Bevel));
        Assert.Empty(Offset([needle], -10000, miterLimit: 200));
        Assert.Empty(Offset([needle], -10000, JoinType.Round, arcTolerance: 10000));

        // the same for a hole when its outer grows
        Paths64 hole = [Square(-50000, -50000, 100000), [new(0, -1000), new(0, -999), new(25, -1000)]];
        Assert.Single(Offset([hole], 10000, JoinType.Bevel));
    }

    [Theory]
    [InlineData(3.0)]
    [InlineData(6.0)]
    [InlineData(9.0)]
    public void Miter_that_reaches_out_of_range_is_refused(double miterLimit)
    {
        var offset = new ClipperOffset(miterLimit);
        offset.AddPath(
            miterLimit switch
            {
                3.0 => [new(0, -1), new(2, 0), new(0, 1)],
                6.0 => [new(-12, 0), new(12, 0), new(0, 5)],
                _ => [new(0, -1), new(8, 0), new(0, 1)],
            },
            JoinType.Miter, EndType.Polygon);

        Assert.Throws<ArgumentOutOfRangeException>(() => offset.Execute(1L << 60, []));
    }

    [Fact]
    public void Square_around_a_point_can_be_wider_than_an_int() =>
        Assert.Equal(Math.Pow(2, 68), Geometry.Area(Offset([[[new(0, 0)]]], 1L << 33, JoinType.Square)));

    private static Path64 Square(long left, long top, long size, bool clockwise = false)
    {
        Path64 path = [new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size)];

        if (clockwise) path.Reverse();

        return path;
    }

    private static Paths64 Offset(List<Paths64> groups, double delta, JoinType join = JoinType.Miter,
        EndType end = EndType.Polygon, double miterLimit = 2, double arcTolerance = 0, bool reverse = false)
    {
        var offset = new ClipperOffset(miterLimit, arcTolerance, reverseSolution: reverse);

        foreach (Paths64 group in groups) offset.AddPaths(group, join, end);

        var solution = new Paths64();
        offset.Execute(delta, solution);

        if (CppClipper.IsAvailable)
        {
            List<OffsetPaths> input = groups
                .Select(g => new OffsetPaths([.. g.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray())], join, end)).ToList();
            Assert.Null(OffsetComparison.FindDifference(
                new OffsetInput(input, delta, miterLimit, arcTolerance, ReverseSolution: reverse), () => { }));
        }

        return solution;
    }

    private static double[] SortedAreas(Paths64 paths) => [.. paths.Select(Geometry.Area).Order()];

    private static void AssertSame(Paths64 expected, Paths64 actual)
    {
        Assert.Equal(expected.Count, actual.Count);

        for (int i = 0; i < expected.Count; i++) Assert.Equal(expected[i].AsEnumerable(), actual[i]);
    }
}
