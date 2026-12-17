using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

public class AreaComparisonTests(ITestOutputHelper output)
{
    /// <summary>Set to compare more inputs than the short run does.</summary>
    private const string CountVariable = "POLYKERF_AREA_SETS";

    // moving the ends of an edge by up to half a unit each way moves the edge by up to this much
    private const double MaxShift = 0.71;

    /// <summary>At this scale a 0 to 50 grid has four decimals, and the engine's rounding hardly shows.</summary>
    [Fact]
    public void Area_matches_an_independent_calculation_with_four_decimals() => Compare(10_000);

    /// <summary>On the bare grid every crossing gets rounded, often onto another edge.</summary>
    [Fact]
    public void Area_matches_an_independent_calculation_on_a_coarse_grid() => Compare(1);

    /// <summary>The clip runs from 14,31 to 7,45 and back to 13,33 on one line. Rounding opens that into a sliver, here and
    /// in the original.</summary>
    [Theory]
    [InlineData(10)]
    [InlineData(10_000)]
    [InlineData(1_000_000)]
    public void Limit_allows_for_a_sliver_that_rounding_opens(long scale)
    {
        ClipInput input = RandomInput.Scale(new ClipInput(ClipType.Intersection, FillRule.Negative,
            [[(16, 43), (7, 5), (2, 39), (10, 49)]], [], [[(7, 45), (13, 33), (32, 0), (14, 31)]]), scale);
        Paths64 solution = ClipInput.ToPaths64(ResultCheck.GetPaths(EngineComparison.Run(input).Closed));
        (double expected, double perimeter) = FaceArea.Measure(input);

        Assert.InRange(Math.Abs(Geometry.Area(solution) - expected), (perimeter * MaxShift) + 1, GetLimit(perimeter, solution));
    }

    [Fact]
    public void Limit_is_that_of_the_faces_without_a_sliver()
    {
        ClipInput input = RandomInput.Scale(new ClipInput(ClipType.Intersection, FillRule.NonZero,
            [[(0, 0), (30, 0), (30, 30), (0, 30)]], [], [[(10, 10), (40, 5), (20, 40)]]), 10_000);
        Paths64 solution = ClipInput.ToPaths64(ResultCheck.GetPaths(EngineComparison.Run(input).Closed));
        double limit = (FaceArea.Measure(input).Perimeter * MaxShift) + 1;

        Assert.Equal(limit, GetLimit(FaceArea.Measure(input).Perimeter, solution), limit / 1_000);
    }

    private void Compare(long scale)
    {
        int count = int.TryParse(Environment.GetEnvironmentVariable(CountVariable), CultureInfo.InvariantCulture,
            out int value) ? value : 2_000;
        var differing = new ConcurrentBag<(double Ratio, long Number, double Ours, double Expected)>();
        int compared = 0, filled = 0;

        Parallel.For(0, count, FaceArea.Workers, number =>
        {
            ClipInput input = RandomInput.Scale(RandomInput.CreateOnGrid(number), scale);
            var solution = new Paths64();
            var clipper = new Clipper64();
            clipper.AddSubject(ClipInput.ToPaths64(input.Subjects));
            clipper.AddClip(ClipInput.ToPaths64(input.Clips));
            Assert.True(clipper.Execute(input.Operation, input.FillRule, solution));

            double ours = Geometry.Area(solution);
            (double expected, double perimeter) = FaceArea.Measure(input);
            double ratio = Math.Abs(ours - expected) / GetLimit(perimeter, solution);
            Interlocked.Increment(ref compared);

            if (expected > 0) Interlocked.Increment(ref filled);
            if (ratio > 1) differing.Add((ratio, number, ours / scale / scale, expected / scale / scale));
        });

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Scale {scale}: {compared} areas compared, {filled} of them not empty, {differing.Count} differ."));

        foreach ((double ratio, long number, double ours, double expected) in differing.OrderByDescending(d => d.Ratio).Take(20))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{number}: {ours} instead of {expected}, {ratio:F2} times the limit\n{RandomInput.CreateOnGrid(number)}"));
        }

        Assert.Empty(differing);
        Assert.Equal(count, compared);
    }

    /// <summary>How far the area may be off by rounding, given the length of the filled faces' edges.</summary>
    /// <remarks>Rounding can also open an input edge that goes there and back into a sliver up to twice MaxShift wide.
    /// No face lies there, but the solution's edges are then longer than the faces' by twice the sliver's length. A
    /// missing region makes them shorter, and an extra one wider than a sliver adds more area than its edges allow for.</remarks>
    internal static double GetLimit(double facesPerimeter, Paths64 solution)
    {
        double length = 0;

        foreach (Path64 path in solution)
        {
            for (int i = 0; i < path.Count; i++)
                length += Math.Sqrt(Geometry.DistanceSqr(path[i], path[(i + 1) % path.Count]));
        }

        return (Math.Max(facesPerimeter, length) * MaxShift) + 1;
    }
}
