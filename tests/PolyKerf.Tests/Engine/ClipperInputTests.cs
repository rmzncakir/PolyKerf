using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PolyKerf.Tests.Data;
using Xunit;

namespace PolyKerf.Tests.Engine;

public class ClipperInputTests
{
    private static readonly PathD Square = [new(0, 0), new(10, 0), new(10, 10), new(0, 10)];
    private static readonly ClipType[] Operations =
        [ClipType.Intersection, ClipType.Union, ClipType.Difference, ClipType.Xor];

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(1e300)]
    [InlineData(2.4e14)] // 2^61 / 10^4 is a little less
    public void Coordinate_the_engine_cannot_hold_is_refused(double value)
    {
        PathsD good = [Square];

        foreach (PathsD bad in new PathsD[] { [Square, [new(value, 0), new(1, 0), new(1, 1)]], [[new(0, value)]] })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.Union(bad, good, FillRule.NonZero, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.Union(good, bad, FillRule.NonZero, 4));
        }
    }

    [Fact]
    public void Refused_paths_leave_the_object_as_it_was()
    {
        var clipper = new Clipper64();
        clipper.AddSubject([[new(0, 0), new(10, 0), new(10, 10), new(0, 10)]]);

        Assert.Throws<ArgumentOutOfRangeException>(() => clipper.AddSubject(
            [[new(20, 0), new(30, 0), new(30, 10)], [new(0, 0), new(long.MinValue, 0), new(0, 5)]]));

        var solution = new Paths64();
        Assert.True(clipper.Execute(ClipType.Union, FillRule.NonZero, solution));
        Assert.Equal(100, Geometry.Area(solution));
    }

    [Fact]
    public void Largest_coordinates_work()
    {
        const long max = Geometry.MaxCoord;
        Paths64 all = [[new(-max, -max), new(max, -max), new(max, max), new(-max, max)]];

        Path64 solution = Assert.Single(Clipper.Intersect(all, all, FillRule.NonZero));

        Assert.Equal(all[0].OrderBy(pt => (pt.X, pt.Y)), solution.OrderBy(pt => (pt.X, pt.Y)));
    }

    [Theory]
    [InlineData(-9)]
    [InlineData(9)]
    public void Number_of_decimals_is_checked(int precision)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClipperD(precision));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.Union([Square], [Square], FillRule.NonZero, precision));
    }

    [Fact]
    public void Null_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => Clipper.Union((PathsD)null!, FillRule.NonZero));
        Assert.Throws<ArgumentNullException>(() => Clipper.Union((Paths64)null!, FillRule.NonZero));
        Assert.Throws<ArgumentNullException>(() => Clipper.Union(new PathsD { null! }, FillRule.NonZero));
        Assert.Throws<ArgumentNullException>(() => Clipper.Union(new Paths64 { null! }, FillRule.NonZero));
        Assert.Throws<ArgumentNullException>(
            () => new Clipper64().Execute(ClipType.Union, FillRule.NonZero, (Paths64)null!));
    }

    [Fact]
    public void Refused_argument_has_the_name_the_caller_gave_it()
    {
        PathsD bad = [[new(double.NaN, 0), new(1, 0), new(1, 1)]];

        Assert.Equal("subject", Assert.Throws<ArgumentNullException>(
            () => Clipper.BooleanOp(ClipType.Union, (PathsD)null!, null, FillRule.NonZero)).ParamName);
        Assert.Equal("subject", Assert.Throws<ArgumentNullException>(
            () => Clipper.Union((Paths64)null!, FillRule.NonZero)).ParamName);
        Assert.Equal("clip", Assert.Throws<ArgumentOutOfRangeException>(
            () => Clipper.Intersect([Square], bad, FillRule.NonZero)).ParamName);
        Assert.Equal("paths", Assert.Throws<ArgumentOutOfRangeException>(() => new ClipperD().AddClip(bad)).ParamName);
    }

    [Fact]
    public void Undefined_operation_or_fill_rule_is_refused()
    {
        var solution = new Paths64();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Clipper64().Execute((ClipType)5, FillRule.NonZero, solution));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Clipper64().Execute(ClipType.Union, (FillRule)4, solution));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ClipperD().Execute(ClipType.Union, (FillRule)(-1), new PathsD()));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.Union([Square], (FillRule)7));
    }

    [Fact]
    public void Union_of_one_set_keeps_the_decimals_asked_for()
    {
        PathsD square = [[new(0, 0), new(1.2345, 0), new(1.2345, 1.2345), new(0, 1.2345)]];

        Assert.Equal(new RectD(0, 0, 1.2345, 1.2345), Clipper.GetBounds(Clipper.Union(square, FillRule.NonZero, 4)));
        Assert.Equal(new RectD(0, 0, 1.23, 1.23), Clipper.GetBounds(Clipper.Union(square, FillRule.NonZero)));
    }

    [Fact]
    public void Paths_without_an_area_add_nothing()
    {
        PathsD empty =
        [
            [], [new(1, 1)], [new(1, 1), new(5, 5)], [new(2, 2), new(2, 2), new(2, 2)], [new(0, 0), new(5, 5), new(9, 9)],
            [new(0, 0), new(5, 0), new(0, 0), new(5, 0)],
        ];

        foreach (ClipType operation in Operations)
        foreach (FillRule fillRule in Enum.GetValues<FillRule>())
        {
            Assert.Empty(Clipper.BooleanOp(operation, empty, empty, fillRule, 4));
            Assert.Empty(Clipper.BooleanOp(operation, new PathsD(), null, fillRule, 4));
        }

        PathsD solution = Clipper.Union([Square, .. empty], FillRule.NonZero);
        Assert.Equal(Square.Order(Points), Assert.Single(solution).Order(Points));
    }

    [Fact]
    public void Coordinates_with_the_kept_decimals_come_back_unchanged()
    {
        var random = new Random(20261217);

        for (int decimals = 0; decimals <= 8; decimals++)
        {
            for (int i = 0; i < 2_000; i++)
            {
                var path = new PathD();

                for (int j = 0; j < 3; j++)
                    path.Add(new PointD(Decimal(random, decimals), Decimal(random, decimals)));

                PathsD solution = Clipper.Union([path], [], FillRule.NonZero, decimals);

                // a sliver may round away, but nothing may move
                foreach (PointD pt in solution.SelectMany(p => p)) Assert.Contains(pt, path);

                if (decimals < 5) Assert.Equal(path.Order(Points), Assert.Single(solution).Order(Points));
            }
        }
    }

    [Fact]
    public void Scaling_to_integers_and_back_moves_no_value()
    {
        var random = new Random(20261217);

        for (int decimals = 0; decimals <= 8; decimals++)
        {
            var scale = new DecimalScale(decimals);

            for (int i = 0; i < 100_000; i++)
            {
                PathD path = [new(Decimal(random, decimals), -Decimal(random, decimals))];
                Assert.Equal(path[0], scale.ToPathD(scale.ToPath64(path, nameof(path)))[0]);
            }
        }
    }

    [Fact]
    public void Negative_number_of_decimals_rounds_to_tens()
    {
        PathsD solution = Clipper.Union([[new(1, 2), new(104, 1), new(98, 97), new(-3, 103)]], [], FillRule.NonZero, -1);

        PathD expected = [new(0, 0), new(100, 0), new(100, 100), new(0, 100)];
        Assert.Equal(expected.Order(Points), Assert.Single(solution).Order(Points));
    }

    [Fact]
    public void Operations_leave_their_input_alone()
    {
        PathsD subject = [[.. Square]];
        PathsD clip = [[new(5, 5), new(15, 5), new(15, 15), new(5, 15)]];

        Assert.Equal(25, Area(Clipper.Intersect(subject, clip, FillRule.NonZero, 4)), 1e-9);
        Assert.Equal(175, Area(Clipper.Union(subject, clip, FillRule.NonZero, 4)), 1e-9);
        Assert.Equal(75, Area(Clipper.Difference(subject, clip, FillRule.NonZero, 4)), 1e-9);
        Assert.Equal(150, Area(Clipper.Xor(subject, clip, FillRule.NonZero, 4)), 1e-9);
        Assert.Equal(Square, Assert.Single(subject));
        Assert.Equal(4, Assert.Single(clip).Count);
    }

    [Fact]
    public void Solution_may_be_the_list_that_was_added()
    {
        Paths64 paths = [[new(0, 0), new(10, 0), new(10, 10), new(0, 10)], [new(5, 5), new(15, 5), new(15, 15), new(5, 15)]];
        var clipper = new Clipper64();
        clipper.AddSubject(paths);

        Assert.True(clipper.Execute(ClipType.Union, FillRule.NonZero, paths));
        Assert.Equal(175, Geometry.Area(paths));
    }

    [Fact]
    public void Reused_object_gives_what_a_new_one_gives()
    {
        var reused = new Clipper64();

        for (int number = 0; number < 5_000; number++)
        {
            ClipInput input = RandomInput.Create(number);
            reused.Clear();
            Add(reused, input);

            // the second run uses the paths kept from the first, after an operation that differs
            ClipType other = Operations[(number + 1) % 4];
            Assert.True(reused.Execute(other, input.FillRule, new Paths64()));
            AssertSame(number, Execute(Fresh(input), input), Execute(reused, input));
        }
    }

    [Fact]
    public void Separate_objects_work_at_the_same_time()
    {
        ClipInput[] inputs = Enumerable.Range(0, 2_000).Select(n => RandomInput.Create(n)).ToArray();
        Paths64[] expected = inputs.Select(input => Execute(Fresh(input), input)).ToArray();

        Parallel.For(0, 10 * inputs.Length, i =>
        {
            int number = i % inputs.Length;
            AssertSame(number, expected[number], Execute(Fresh(inputs[number]), inputs[number]));
        });
    }

    [Fact]
    public void Functions_give_what_the_object_gives()
    {
        for (int number = 0; number < 400; number++)
        {
            ClipInput input = RandomInput.CreateOnGrid(number);
            Paths64 subject = ClipInput.ToPaths64(input.Subjects), clip = ClipInput.ToPaths64(input.Clips);
            Paths64 result = input.Operation switch
            {
                ClipType.Intersection => Clipper.Intersect(subject, clip, input.FillRule),
                ClipType.Union => Clipper.Union(subject, clip, input.FillRule),
                ClipType.Difference => Clipper.Difference(subject, clip, input.FillRule),
                _ => Clipper.Xor(subject, clip, input.FillRule),
            };

            AssertSame(number, Execute(Fresh(input), input), result);
        }
    }

    [Fact]
    public void Decimal_tree_holds_what_the_integer_tree_holds()
    {
        var scale = new DecimalScale(2);
        int compared = 0;

        for (int number = 0; number < 1_000; number++)
        {
            ClipInput input = RandomInput.Create(number);

            // dividing by 100 and scaling back gives the same integers only while doubles hold them exactly
            if (new[] { input.Subjects, input.OpenSubjects, input.Clips }.SelectMany(paths => paths).SelectMany(path => path)
                .Any(pt => Math.Abs(pt.X) > 1L << 40 || Math.Abs(pt.Y) > 1L << 40))
            {
                continue;
            }

            var expected = new PolyTree64();
            var expectedOpen = new Paths64();
            Assert.True(Fresh(input).Execute(input.Operation, input.FillRule, expected, expectedOpen));

            var clipper = new ClipperD(2);
            clipper.AddSubject(Hundredths(input.Subjects));
            clipper.AddOpenSubject(Hundredths(input.OpenSubjects));
            clipper.AddClip(Hundredths(input.Clips));
            var tree = new PolyTreeD();
            var open = new PathsD();
            Assert.True(clipper.Execute(input.Operation, input.FillRule, tree, open));

            AssertSame(number, expectedOpen, scale.ToPaths64(open, nameof(open)));
            AssertSameTree(number, expected, tree, scale);
            compared++;
        }

        Assert.True(compared > 500, $"Only {compared} inputs were small enough.");
    }

    private static PathsD Hundredths(IEnumerable<(long X, long Y)[]> paths) =>
        [.. paths.Select(path => new PathD(path.Select(pt => new PointD(pt.X / 100.0, pt.Y / 100.0))))];

    private static void AssertSameTree(int number, PolyTree64 expected, PolyTreeD actual, DecimalScale scale)
    {
        Assert.True(expected.Count == actual.Count && expected.IsHole == actual.IsHole &&
            scale.ToPathD(expected.Polygon).SequenceEqual(actual.Polygon), $"Input {number} gave another tree.");

        // the children by index on one side, and as a plain list on the other
        int i = 0;

        foreach (PolyTreeD child in (IEnumerable)actual) AssertSameTree(number, (PolyTree64)expected[i++], child, scale);
    }

    private static Comparer<PointD> Points { get; } =
        Comparer<PointD>.Create((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

    private static double Decimal(Random random, int decimals) =>
        Math.Round(random.NextDouble() * 3000, decimals, MidpointRounding.AwayFromZero);

    private static double Area(PathsD paths) => Geometry.Area(new DecimalScale(4).ToPaths64(paths, nameof(paths))) / 1e8;

    private static Clipper64 Fresh(ClipInput input)
    {
        var clipper = new Clipper64();
        Add(clipper, input);
        return clipper;
    }

    private static void Add(Clipper64 clipper, ClipInput input)
    {
        clipper.AddSubject(ClipInput.ToPaths64(input.Subjects));
        clipper.AddOpenSubject(ClipInput.ToPaths64(input.OpenSubjects));
        clipper.AddClip(ClipInput.ToPaths64(input.Clips));
    }

    private static Paths64 Execute(Clipper64 clipper, ClipInput input)
    {
        var closed = new Paths64();
        var open = new Paths64();
        Assert.True(clipper.Execute(input.Operation, input.FillRule, closed, open));
        closed.AddRange(open);
        return closed;
    }

    private static void AssertSame(int number, Paths64 expected, Paths64 actual) =>
        Assert.True(expected.Count == actual.Count && expected.Zip(actual).All(p => p.First.SequenceEqual(p.Second)),
            $"Input {number} gave another result.");
}
