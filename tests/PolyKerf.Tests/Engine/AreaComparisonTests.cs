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
            double ratio = Math.Abs(ours - expected) / (perimeter * MaxShift + 1);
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
}
