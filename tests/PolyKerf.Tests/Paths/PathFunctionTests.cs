using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Paths;

public class PathFunctionTests(ITestOutputHelper output)
{
    public static bool IsAvailable => CppClipper.IsAvailable;

    /// <summary>Both coordinate types, with the random input of the clipping tests.</summary>
    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Random_input_gives_the_same_numbers_as_the_original()
    {
        const int count = 20_000;
        int compared = 0, simplified = 0;

        for (int number = 0; number < count; number++)
        {
            // the C++ bridge leaves out empty paths
            ClipInput input = RandomInput.Create(number);
            List<(long X, long Y)[]> raw = input.Subjects.Concat(input.Clips).Concat(input.OpenSubjects).Where(p => p.Length > 0).ToList();

            // of nothing the original returns bounds turned inside out
            if (raw.Count == 0) continue;

            Paths64 paths = ClipInput.ToPaths64(raw);

            // thirds aren't exact in binary
            PathsD pathsD = new(paths.Select(path => new PathD(path.Select(pt => new PointD(pt.X / 3.0, pt.Y / 7.0)))));
            Rect64 bounds = Clipper.GetBounds(paths);
            RectD boundsD = Clipper.GetBounds(pathsD);

            Assert.Equal(CppClipper.Measure(raw), (Clipper.Area(paths), bounds));
            Assert.Equal(CppClipper.Measure(pathsD), (Clipper.Area(pathsD), boundsD));

            long dx = number * 7919L % 1000 - 500, dy = -number;
            Assert.Equal(CppClipper.Translate(raw, dx, dy), Pack(Clipper.TranslatePaths(paths, dx, dy)));
            Assert.Equal(CppClipper.Translate(pathsD, dx / 9.0, dy), CppClipper.Pack(Clipper.TranslatePaths(pathsD, dx / 9.0, dy)));

            double size = Math.Max((double)bounds.right - bounds.left, (double)bounds.bottom - bounds.top);

            compared++;

            foreach (double epsilon in new[] { 0, size / 100, size / 10 * (number % 10) })
            {
                Paths64 kept = Clipper.RamerDouglasPeucker(paths, epsilon);
                Assert.Equal(CppClipper.Simplify(raw, epsilon), Pack(kept));
                Assert.Equal(CppClipper.Simplify(pathsD, epsilon / 5), CppClipper.Pack(Clipper.RamerDouglasPeucker(pathsD, epsilon / 5)));

                if (kept.Sum(p => p.Count) < paths.Sum(p => p.Count)) simplified++;
            }
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{compared} inputs compared with C++, {simplified} simplifications left out points."));
        Assert.InRange(compared, count * 9 / 10, count);
        Assert.InRange(simplified, count / 10, 3 * count);
    }

    [Fact]
    public void Area_has_the_sign_of_the_direction()
    {
        PathD square = [new(0, 0), new(10, 0), new(10, 10), new(0, 10)], hole = [new(2, 2), new(2, 4), new(4, 4), new(4, 2)];

        Assert.Equal(100, Clipper.Area(square));
        Assert.Equal(-4, Clipper.Area(hole));
        Assert.Equal(96, Clipper.Area(new PathsD { square, hole }));
        Assert.Equal(0, Clipper.Area(new PathD { new(0, 0), new(5, 5) }));
        Assert.Equal(0, Clipper.Area(new Paths64()));
        Assert.True(double.IsNaN(Clipper.Area(new PathD { new(0, 0), new(double.NaN, 0), new(5, 5) })));
        Assert.Throws<OverflowException>(
            () => Clipper.Area(new Path64 { new(0, long.MaxValue), new(5, long.MaxValue), new(0, 0) }));
    }

    [Fact]
    public void Bounds_of_nothing_are_empty()
    {
        Assert.Equal(default, Clipper.GetBounds(new Path64()));
        Assert.Equal(default, Clipper.GetBounds(new Paths64 { new Path64() }));
        Assert.Equal(default, Clipper.GetBounds(new PathD()));
        Assert.Equal(default, Clipper.GetBounds(new PathsD()));

        // an empty path doesn't add the origin
        Assert.Equal(new Rect64(5, 6, 5, 6), Clipper.GetBounds(new Paths64 { new Path64(), new Path64 { new(5, 6) } }));
        Assert.Equal(new RectD(5, 6, 5, 6), Clipper.GetBounds(new PathsD { new PathD(), new PathD { new(5, 6) } }));
    }

    [Fact]
    public void Bounds_do_not_hide_a_coordinate_that_is_not_a_number()
    {
        RectD bounds = Clipper.GetBounds(new PathD { new(1, 2), new(double.NaN, 3), new(5, 4) });

        Assert.True(double.IsNaN(bounds.left) && double.IsNaN(bounds.right));
        Assert.Equal((2, 4), (bounds.top, bounds.bottom));
    }

    [Fact]
    public void Rectangle_with_a_side_that_is_not_a_number_equals_itself()
    {
        RectD bounds = Clipper.GetBounds(new PathD { new(1, 2), new(double.NaN, 3) });

        Assert.True(bounds.Equals(bounds));
        Assert.Contains(bounds, new HashSet<RectD> { bounds });
        Assert.False(bounds == Clipper.GetBounds(new PathD { new(1, 2), new(double.NaN, 3) }));
    }

    [Fact]
    public void Point_is_rounded_from_numbers_only()
    {
        Assert.Equal(new Point64(2, -2), new Point64(1.5, -1.5));
        Assert.Equal("y", Assert.Throws<ArgumentOutOfRangeException>(() => new Point64(1.5, double.NaN)).ParamName);
        Assert.Equal("point", Assert.Throws<ArgumentOutOfRangeException>(
            () => new Point64(new PointD(double.NaN, 0))).ParamName);
    }

    [Fact]
    public void Moving_returns_a_copy()
    {
        Path64 path = [new(1, 2), new(3, 4)];

        Assert.Equal([new(11, -18), new(13, -16)], Clipper.TranslatePath(path, 10, -20).AsEnumerable());
        Assert.Equal([new(1, 2), new(3, 4)], path.AsEnumerable());
        Assert.Equal([new(1.5, 2.25)], Clipper.TranslatePath(new PathD { new(1, 2) }, 0.5, 0.25).AsEnumerable());
        Assert.Throws<OverflowException>(() => Clipper.TranslatePath(path, long.MaxValue, 0));
    }

    [Fact]
    public void Simplifying_leaves_out_points_near_the_line()
    {
        PathD path = [new(0, 0), new(5, 0.4), new(10, 0), new(10, 5), new(9.4, 10), new(0, 10)];

        Assert.Equal([new(0, 0), new(10, 0), new(9.4, 10), new(0, 10)], Clipper.RamerDouglasPeucker(path, 0.5).AsEnumerable());
        Assert.Equal(path.AsEnumerable(), Clipper.RamerDouglasPeucker(path, 0.01));

        // a short path is copied
        PathD shortPath = [new(0, 0), new(5, 0), new(10, 0)], copy = Clipper.RamerDouglasPeucker(shortPath, 1);
        Assert.Equal(shortPath.AsEnumerable(), copy);
        Assert.NotSame(shortPath, copy);
    }

    /// <summary>Documented, and the same in the original: the corner before a repeated point goes, however far off the
    /// line it is.</summary>
    [Fact]
    public void Simplifying_a_path_that_returns_to_a_point_loses_the_corner_before_it()
    {
        PathD path = [new(0, 0), new(10, 0), new(10, 5), new(10, 10), new(0, 10), new(0, 0)];

        double[] solution = CppClipper.Pack(new PathsD { Clipper.RamerDouglasPeucker(path, 0.5) });

        Assert.Equal(CppClipper.Pack(new PathsD { new PathD { new(0, 0), new(10, 0), new(10, 10) } }), solution);

        if (CppClipper.IsAvailable) Assert.Equal(CppClipper.Simplify(new PathsD { path }, 0.5), solution);

        // without the repeated point it stays
        path.RemoveAt(path.Count - 1);
        Assert.Equal([new(0, 0), new(10, 0), new(10, 10), new(0, 10)], Clipper.RamerDouglasPeucker(path, 0.5).AsEnumerable());
    }

    /// <summary>Each split peels off a single point, which would use up the stack if it were recursive.</summary>
    [Fact]
    public void Simplifying_goes_as_deep_as_it_needs()
    {
        Path64 path = new(Enumerable.Range(0, 20_000).Select(i => new Point64(i * 10, i % 2 == 0 ? 1000 : -1000)));

        Assert.Equal(path.AsEnumerable(), Clipper.RamerDouglasPeucker(path, 1));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(-1.0)]
    public void Simplifying_refuses_a_bad_distance(double epsilon)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.RamerDouglasPeucker(new PathD(), epsilon));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.RamerDouglasPeucker(new Paths64(), epsilon));
    }

    [Fact]
    public void Bad_input_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.RamerDouglasPeucker(new PathD { new(double.NaN, 0) }, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.RamerDouglasPeucker(new PathD { new(0, double.PositiveInfinity) }, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.RamerDouglasPeucker(new Path64 { new(long.MaxValue, 0) }, 1));
        Assert.Throws<ArgumentNullException>(() => Clipper.RamerDouglasPeucker((PathD)null!, 1));
        Assert.Throws<ArgumentNullException>(() => Clipper.Area((PathD)null!));
        Assert.Throws<ArgumentNullException>(() => Clipper.GetBounds((PathsD)null!));
        Assert.Throws<ArgumentNullException>(() => Clipper.GetBounds(new PathsD { null! }));
        Assert.Throws<ArgumentNullException>(() => Clipper.GetBounds(new Paths64 { new Path64(), null! }));
        Assert.Throws<ArgumentNullException>(() => Clipper.TranslatePath((Path64)null!, 1, 1));
    }

    private static long[] Pack(Paths64 paths) =>
        CppClipper.Pack(paths.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray()).ToList());
}
