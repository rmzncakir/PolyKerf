using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using Xunit;

namespace PolyKerf.Tests.Offset;

public class InflatePathsTests
{
    private static readonly PathD Square = [new(0, 0), new(100, 0), new(100, 100), new(0, 100)];
    private static readonly PathD Hole = [new(30, 30), new(30, 70), new(70, 70), new(70, 30)];

    [Theory]
    [InlineData(0.0)] // 1/500 of the distance
    [InlineData(0.01)]
    [InlineData(0.5)]
    public void Round_offset_keeps_its_distance_within_the_arc_tolerance(double arcTolerance)
    {
        const double delta = 12.5;
        double tolerance = arcTolerance > 0 ? arcTolerance : delta / 500;

        PathD solution = Assert.Single(Inflate([Square], delta, arcTolerance));

        for (int i = 0; i < solution.Count; i++)
        {
            PointD a = solution[i], b = solution[(i + 1) % solution.Count];

            Assert.Equal(delta, DistanceToSquare(a), 2e-4);
            Assert.InRange(DistanceToSquare(new PointD((a.x + b.x) / 2, (a.y + b.y) / 2)), delta - tolerance - 2e-4, delta + 2e-4);
        }
    }

    [Fact]
    public void Object_gives_what_the_function_gives()
    {
        Paths64 square = [[new(0, 0), new(1000, 0), new(1000, 1000), new(0, 1000)]];
        var offset = new ClipperOffset();
        var mitred = new Paths64();
        var rounded = new Paths64();

        // a limit under the square root of 2 cuts off right angles
        offset.AddPaths(square, JoinType.Miter, EndType.Polygon);
        offset.MiterLimit = 1.2;
        offset.Execute(50, mitred);

        Assert.Equal(1.2, offset.MiterLimit);
        Assert.Equal(Clipper.InflatePaths(square, 50, JoinType.Miter, EndType.Polygon, 1.2).ToString(), mitred.ToString());
        Assert.NotEqual(Clipper.InflatePaths(square, 50, JoinType.Miter, EndType.Polygon).ToString(), mitred.ToString());

        offset.Clear();
        offset.AddPaths(square, JoinType.Round, EndType.Polygon);
        offset.ArcTolerance = 5;
        offset.Execute(50, rounded);

        Assert.Equal(5, offset.ArcTolerance);
        Assert.Equal(Clipper.InflatePaths(square, 50, JoinType.Round, EndType.Polygon, arcTolerance: 5).ToString(),
            rounded.ToString());
        Assert.NotEqual(Clipper.InflatePaths(square, 50, JoinType.Round, EndType.Polygon).ToString(), rounded.ToString());

        // a value that isn't a number is refused, and the one before is kept
        Assert.Throws<ArgumentOutOfRangeException>(() => offset.MiterLimit = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => offset.ArcTolerance = double.NaN);
        Assert.Equal(1.2, offset.MiterLimit);
        Assert.Equal(5, offset.ArcTolerance);

        offset.Clear();
        offset.Execute(50, rounded);

        Assert.Empty(rounded);
    }

    [Fact]
    public void Smaller_arc_tolerance_gives_more_points()
    {
        int[] counts = Enumerable.Range(0, 4).Select(n => Inflate([Square], 10, 1 / Math.Pow(10, n))[0].Count).ToArray();

        Assert.Equal(counts.Order(), counts);
        Assert.Equal(counts.Length, counts.Distinct().Count());
    }

    [Fact]
    public void Growing_a_polygon_shrinks_its_hole()
    {
        PathsD solution = Inflate([Square, Hole], 5, 0);

        Assert.Equal(2, solution.Count);
        Assert.Equal((100 * 100) + (4 * 100 * 5) + (Math.PI * 25), Area(solution.MaxBy(Area)!), 1.0);

        // the hole's corners stay sharp, since they turn the other way
        Assert.Equal(-30.0 * 30, Area(solution.MinBy(Area)!), 1e-6);
    }

    [Fact]
    public void Shrunk_shapes_disappear_at_half_their_width()
    {
        Assert.Equal(1.0, Area(Assert.Single(Inflate([Square], -49.5, 0))), 1e-6);
        Assert.Empty(Inflate([Square], -50, 0));
        Assert.Empty(Inflate([Square], -51, 0));
        Assert.Empty(Inflate([Square], -1e6, 0));

        // the frame around the hole is 30 wide, but its corners are further from the hole's: 30 * sqrt(2) / (1 + sqrt(2))
        Assert.Single(Inflate([Square, Hole], -14.9, 0), path => Area(path) > 0);
        Assert.Equal(4, Inflate([Square, Hole], -15.1, 0).Count);
        Assert.Equal(4, Inflate([Square, Hole], -17.5, 0).Count);
        Assert.Empty(Inflate([Square, Hole], -17.6, 0));

        // a hole filled by growth goes too
        Assert.Single(Inflate([Square, Hole], 20, 0));
    }

    [Fact]
    public void Shrinking_can_split_a_shape()
    {
        // two squares joined by a neck 2 wide
        PathD dumbbell =
        [
            new(0, 0), new(20, 0), new(20, 9), new(40, 9), new(40, 0), new(60, 0), new(60, 20), new(40, 20), new(40, 11),
            new(20, 11), new(20, 20), new(0, 20),
        ];

        Assert.Single(Inflate([dumbbell], -0.9, 0));
        Assert.Equal(2, Inflate([dumbbell], -1.1, 0).Count);
    }

    [Fact]
    public void Shape_that_crosses_itself_grows_on_both_sides()
    {
        PathD bow = [new(0, 0), new(10, 10), new(10, 0), new(0, 10)];

        PathsD solution = Inflate([bow], 1, 0);

        Assert.True(solution.Sum(Area) > 50);
        Assert.All(solution, path => Assert.True(Area(path) > 0));
    }

    [Theory]
    [InlineData(3.0)]
    [InlineData(-3.0)]
    public void Direction_of_the_paths_does_not_matter(double delta)
    {
        PathsD reversed = [[.. Square.AsEnumerable().Reverse()], [.. Hole.AsEnumerable().Reverse()]];

        Assert.Equal(Inflate([Square, Hole], delta, 0).Sum(Area), Inflate(reversed, delta, 0).Sum(Area), 1e-3);
    }

    [Fact]
    public void Offset_without_a_distance_only_merges()
    {
        PathsD solution = Inflate([Square, [new(50, 50), new(150, 50), new(150, 150), new(50, 150)]], 0, 0);

        Assert.Equal(17500, Area(Assert.Single(solution)), 1e-6);
    }

    [Fact]
    public void Lines_are_widened_to_both_sides()
    {
        PathsD line = [[new(0, 0), new(100, 0)]];

        double Widened(JoinType join, EndType end) =>
            Clipper.InflatePaths(line, 5, join, end, precision: 4).Sum(Area);

        Assert.Equal(1000, Widened(JoinType.Miter, EndType.Butt), 1e-6);
        Assert.Equal(1100, Widened(JoinType.Miter, EndType.Square), 1e-6);
        Assert.Equal(1000 + (Math.PI * 25), Widened(JoinType.Round, EndType.Round), 0.5);
    }

    [Fact]
    public void Paths_without_an_area_can_only_grow()
    {
        PathsD flat = [[], [new(5, 5)], [new(0, 0), new(50, 0)], [new(0, 0), new(50, 0), new(20, 0)]];

        Assert.NotEmpty(Inflate(flat, 2, 0));
        Assert.Empty(Inflate(flat, -2, 0));
        Assert.Empty(Inflate([], 2, 0));
        Assert.Empty(Inflate([[]], 2, 0));
        Assert.Equal(Math.PI * 4, Area(Assert.Single(Inflate([[new(5, 5)]], 2, 0))), 0.1);
    }

    [Theory]
    [InlineData(EndType.Polygon)]
    [InlineData(EndType.Round)]
    [InlineData(EndType.Square)]
    public void Single_point_becomes_a_circle_only_with_round_joins(EndType endType)
    {
        Paths64 point = [[new(5, 5)]];

        // the join type decides, as in the C++ version. The former C# version went by the end type.
        Assert.Equal(Math.PI * 1e6, Geometry.Area(Clipper.InflatePaths(point, 1000, JoinType.Round, endType)), Math.PI * 1e4);
        Assert.Equal(2000.0 * 2000, Geometry.Area(Clipper.InflatePaths(point, 1000, JoinType.Bevel, endType)));
        Assert.Equal(2000.0 * 2000, Geometry.Area(Clipper.InflatePaths(point, 1000, JoinType.Miter, endType)));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(1e300)]
    [InlineData(2.3e14)] // just fits by itself, but not from 100 on
    public void Distance_the_engine_cannot_hold_is_refused(double delta)
    {
        PathsD far = [[new(1e14, 0), new(1.1e14, 0), new(1.1e14, 1e13)]];

        Assert.Throws<ArgumentOutOfRangeException>(() => Inflate(far, delta, 0));
    }

    [Fact]
    public void Bad_input_is_refused()
    {
        PathsD good = [Square];

        Assert.Throws<ArgumentOutOfRangeException>(() => Inflate([[new(double.NaN, 0), new(1, 0), new(1, 1)]], 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Inflate([[new(1e300, 0), new(1, 0), new(1, 1)]], 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Inflate(good, 1, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Clipper.InflatePaths(good, 1, JoinType.Miter, EndType.Polygon, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => Clipper.InflatePaths(good, 1, JoinType.Round, EndType.Polygon, precision: 9));
        Assert.Throws<ArgumentNullException>(
            () => Clipper.InflatePaths((PathsD)null!, 1, JoinType.Round, EndType.Polygon));
        Assert.Throws<ArgumentNullException>(
            () => Clipper.InflatePaths((Paths64)null!, 1, JoinType.Round, EndType.Polygon));
    }

    [Fact]
    public void Undefined_types_and_settings_are_refused_by_name()
    {
        var offset = new ClipperOffset();
        Path64 square = [new(0, 0), new(10, 0), new(10, 10), new(0, 10)];

        Assert.Equal("joinType", Assert.Throws<ArgumentOutOfRangeException>(
            () => offset.AddPath(square, (JoinType)4, EndType.Polygon)).ParamName);
        Assert.Equal("endType", Assert.Throws<ArgumentOutOfRangeException>(
            () => offset.AddPaths([square], JoinType.Round, (EndType)5)).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => offset.AddPaths([], (JoinType)(-1), EndType.Polygon));
        Assert.Equal("miterLimit", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ClipperOffset(double.NaN)).ParamName);
        Assert.Equal("arcTolerance", Assert.Throws<ArgumentOutOfRangeException>(
            () => new ClipperOffset(arcTolerance: double.NaN)).ParamName);

        // nothing was added
        var solution = new Paths64();
        offset.Execute(10, solution);
        Assert.Empty(solution);
    }

    [Fact]
    public void Refused_distance_leaves_the_solution_and_the_paths_as_they_were()
    {
        var offset = new ClipperOffset();
        offset.AddPath([new(0, 0), new(1000, 0), new(1000, 1000), new(0, 1000)], JoinType.Miter, EndType.Polygon);
        Paths64 solution = [[new(1, 2)]];

        Assert.Throws<ArgumentOutOfRangeException>(() => offset.Execute(double.NaN, solution));
        Assert.Equal(new Point64(1, 2), Assert.Single(Assert.Single(solution)));

        offset.Execute(10, solution);
        Assert.Equal(1020 * 1020, Geometry.Area(solution));
    }

    [Fact]
    public void Tiny_arc_tolerance_does_not_use_up_the_memory()
    {
        // the original makes over 700 million steps for a circle here
        Paths64 point = [[new(0, 0)]];
        Paths64 solution = Clipper.InflatePaths(point, 1L << 50, JoinType.Round, EndType.Polygon, arcTolerance: 0.01);

        Assert.Equal(1 << 20, Assert.Single(solution).Count);
    }

    [Fact]
    public void Reused_and_separate_objects_give_the_same_result()
    {
        OffsetInput[] inputs = Enumerable.Range(0, 1_000).Select(n => RandomInput.CreateOffset(n)).ToArray();
        long[]?[] expected = inputs.Select(OffsetComparison.Run).ToArray();

        Parallel.For(0, 5 * inputs.Length, i =>
        {
            int number = i % inputs.Length;
            Assert.Equal(expected[number], OffsetComparison.Run(inputs[number]));
        });

        var reused = new ClipperOffset();
        Paths64 square = [[new(0, 0), new(1000, 0), new(1000, 1000), new(0, 1000)]], first = [], second = [], other = [];
        reused.AddPaths(square, JoinType.Round, EndType.Polygon);
        reused.Execute(50, first);
        reused.Execute(-50, other);
        reused.Execute(50, second);
        Assert.Equal(first.SelectMany(p => p), second.SelectMany(p => p));
        Assert.Equal(900 * 900, Geometry.Area(other));
    }

    private static PathsD Inflate(PathsD paths, double delta, double arcTolerance) =>
        Clipper.InflatePaths(paths, delta, JoinType.Round, EndType.Polygon, 2.0, 4, arcTolerance);

    private static double Area(PathD path) => Geometry.Area(new DecimalScale(4).ToPath64(path, nameof(path))) / 1e8;

    private static double DistanceToSquare(PointD pt)
    {
        double dx = Math.Max(Math.Max(-pt.x, pt.x - 100), 0), dy = Math.Max(Math.Max(-pt.y, pt.y - 100), 0);
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}
