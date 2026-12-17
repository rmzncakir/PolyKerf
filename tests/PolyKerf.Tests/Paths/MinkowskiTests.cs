using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Paths;

public class MinkowskiTests(ITestOutputHelper output)
{
    private static readonly Path64 Small = [new(0, 0), new(10, 0), new(10, 10), new(0, 10)];
    private static readonly Path64 Large = [new(100, 100), new(200, 100), new(200, 200), new(100, 200)];

    public static bool IsAvailable => CppClipper.IsAvailable;

    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Random_input_gives_the_same_points_as_the_original_or_better_ones()
    {
        int corrected = 0;

        RandomRun.Compare(output, "POLYKERF_MINKOWSKI_SETS", 20_000, RandomInput.CreateMinkowski,
            input => FindDifference(input, () => Interlocked.Increment(ref corrected)), Smaller);

        output.WriteLine($"{corrected} of them differ because PolyKerf corrects the original.");
    }

    /// <summary>Every path of every case with the next one, each way round.</summary>
    [Theory(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    [InlineData("CppTests.txt")]
    [InlineData("Polygons.txt")]
    public void Every_case_gives_the_same_points_as_the_original_or_better_ones(string fileName)
    {
        // beyond this many points a pair takes long, and adds nothing but more of the same edges
        (long X, long Y)[][] paths = ClipFile.Load(fileName).SelectMany(c => c.Subjects.Concat(c.Clips))
            .Select(path => path.Take(16).ToArray()).ToArray();
        int compared = 0, corrected = 0;

        for (int i = 1; i < paths.Length && compared < 8_000; i++)
        {
            foreach (bool isSum in new[] { true, false })
            foreach (bool isClosed in new[] { true, false })
            {
                var input = new MinkowskiInput(paths[i - 1], paths[i], isSum, isClosed);
                string? difference = FindDifference(input, () => corrected++);
                Assert.True(difference is null, $"{input}\n{difference}");
                compared++;
            }
        }

        output.WriteLine($"{fileName}: {compared} inputs compared with C++, {corrected} corrected.");
        Assert.NotEqual(0, compared);
    }

    [Fact]
    public void Closed_path_keeps_a_hole_the_pattern_cannot_cover()
    {
        Assert.Equal((110 * 110) - (90 * 90), Clipper.Area(Minkowski.Sum(Small, Large, true)));
        Assert.Equal(new Rect64(100, 100, 210, 210), Clipper.GetBounds(Minkowski.Sum(Small, Large, true)));
        Assert.Equal(new Rect64(90, 90, 200, 200), Clipper.GetBounds(Minkowski.Diff(Small, Large, true)));
    }

    [Fact]
    public void Open_path_is_not_joined_at_its_ends()
    {
        Path64 line = [new(0, 0), new(100, 0), new(100, 100)];

        Assert.Equal((110 * 10) + (100 * 10), Clipper.Area(Minkowski.Sum(Small, line, false)));

        // joined, the diagonal fills the corner
        Assert.True(Clipper.Area(Minkowski.Sum(Small, line, true)) > 2100);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Direction_does_not_change_the_area(bool reversePattern, bool reversePath)
    {
        Path64 pattern = [new(0, 0), new(60, 0), new(60, 20), new(20, 20), new(20, 60), new(0, 60)];
        Path64 path = [new(0, 0), new(300, 40), new(140, 130), new(90, 290)];
        double expected = Clipper.Area(Minkowski.Diff(pattern, path, true));

        if (reversePattern) pattern.Reverse();
        if (reversePath) path.Reverse();

        Assert.Equal(expected, Clipper.Area(Minkowski.Diff(pattern, path, true)));
    }

    [Fact]
    public void Difference_is_where_the_outlines_touch()
    {
        PathD pattern = [new(0, 0), new(6, 0), new(6, 2), new(2, 2), new(2, 6), new(0, 6)];
        PathD path = [new(0, 0), new(30, 4), new(14, 13), new(9, 29)];
        Paths64 result = new DecimalScale(4).ToPaths64(Minkowski.Diff(pattern, path, true, 4), "result");
        var scale = new DecimalScale(4);
        Path64 fixedPart = scale.ToPath64(path, "path");
        int touching = 0;

        for (double x = -9.5; x < 33; x += 1.5)
        for (double y = -9.5; y < 33; y += 1.5)
        {
            Path64 moved = scale.ToPath64(Clipper.TranslatePath(pattern, x, y), "pattern");
            bool touches = Edges(moved).Any(a => Edges(fixedPart).Any(b => Geometry.SegmentsIntersect(a.A, a.B, b.A, b.B)));
            var offset = new Point64(scale.Scale(x), scale.Scale(y));

            // inside an outer, and not in one of its holes
            int depth = result.Count(p => Geometry.PointInPolygon(offset, p) == PointInPolygonResult.IsInside);

            Assert.Equal(touches, depth % 2 == 1);
            touching += touches ? 1 : 0;
        }

        Assert.InRange(touching, 100, 700);

        static IEnumerable<(Point64 A, Point64 B)> Edges(Path64 p) => p.Select((pt, i) => (pt, p[(i + 1) % p.Count]));
    }

    [Fact]
    public void Too_few_points_give_an_empty_result()
    {
        Path64 point = [new(5, 5)];

        foreach (bool isClosed in new[] { true, false })
        {
            Assert.Empty(Minkowski.Sum([], Large, isClosed));
            Assert.Empty(Minkowski.Sum(Small, [], isClosed));
            Assert.Empty(Minkowski.Diff(point, Large, isClosed));
            Assert.Empty(Minkowski.Diff(Small, point, isClosed));
            Assert.Empty(Minkowski.Diff(new PathD(), [], isClosed));

            // two points are enough for the path, and for the pattern if they aren't on one line
            Assert.Equal(200, Clipper.Area(Minkowski.Sum(Small, [new(0, 0), new(10, 0)], isClosed)));
        }
    }

    [Fact]
    public void Decimals_are_kept_as_asked()
    {
        PathD pattern = [new(0, 0), new(0.1234, 0), new(0.1234, 0.1234), new(0, 0.1234)];
        PathD path = [new(0, 0), new(10, 0)];

        Assert.Equal(new RectD(0, 0, 10.1234, 0.1234), Clipper.GetBounds(Minkowski.Sum(pattern, path, false, 4)));
        Assert.Equal(new RectD(0, 0, 10.12, 0.12), Clipper.GetBounds(Minkowski.Sum(pattern, path, false)));
        Assert.Equal(new RectD(-0.1234, -0.1234, 10, 0), Clipper.GetBounds(Minkowski.Diff(pattern, path, false, 4)));
    }

    [Fact]
    public void Bad_input_is_refused()
    {
        PathD good = [new(0, 0), new(1, 0), new(1, 1)], bad = [new(0, 0), new(double.NaN, 0), new(1, 1)];
        Path64 far = [new(Geometry.MaxCoord, 0), new(0, 0), new(0, 5)];

        Assert.Equal("pattern", Assert.Throws<ArgumentOutOfRangeException>(() => Minkowski.Diff(bad, good, true)).ParamName);
        Assert.Equal("path", Assert.Throws<ArgumentOutOfRangeException>(() => Minkowski.Diff(good, bad, true)).ParamName);
        Assert.Throws<ArgumentOutOfRangeException>(() => Minkowski.Sum(good, good, true, 9));
        Assert.Throws<ArgumentOutOfRangeException>(() => Minkowski.Sum(Small, [new(Geometry.MaxCoord + 1, 0), new(0, 0)], true));
        Assert.Throws<ArgumentNullException>(() => Minkowski.Sum(null!, Small, true));
        Assert.Throws<ArgumentNullException>(() => Minkowski.Diff(good, null!, true));

        // both fit, but not their sum
        Assert.Equal("path", Assert.Throws<ArgumentOutOfRangeException>(() => Minkowski.Sum(Small, far, true)).ParamName);
        Assert.NotEmpty(Minkowski.Diff(Small, far, true));
    }

    private static string? FindDifference(MinkowskiInput input, Action onCorrected)
    {
        static Path64 ToPath((long X, long Y)[] path) => new(path.Select(pt => new Point64(pt.X, pt.Y)));

        Path64 pattern = ToPath(input.Pattern), path = ToPath(input.Path);
        Paths64 solution = input.IsSum ? Minkowski.Sum(pattern, path, input.IsClosed) : Minkowski.Diff(pattern, path, input.IsClosed);
        long[] ours = CppClipper.Pack(solution.Select(p => p.Select(pt => (pt.X, pt.Y)).ToArray()).ToList());
        long[] cpp = CppClipper.Run(input);

        if (ours.AsSpan().SequenceEqual(cpp)) return null;

        if (EngineComparison.IsCorrected(Minkowski.Quads(pattern, path, input.IsSum, input.IsClosed), FillRule.NonZero, ours, cpp))
        {
            onCorrected();
            return null;
        }

        return $"Minkowski\nPolyKerf: {string.Join(' ', ours)}\nC++:      {string.Join(' ', cpp)}";
    }

    private static IEnumerable<MinkowskiInput> Smaller(MinkowskiInput input)
    {
        for (int i = 0; i < input.Pattern.Length; i++)
            yield return input with { Pattern = [.. input.Pattern[..i], .. input.Pattern[(i + 1)..]] };

        for (int i = 0; i < input.Path.Length; i++)
            yield return input with { Path = [.. input.Path[..i], .. input.Path[(i + 1)..]] };
    }
}
