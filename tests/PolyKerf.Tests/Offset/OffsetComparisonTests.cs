using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Offset;

public class OffsetComparisonTests(ITestOutputHelper output)
{
    private const int ShortRun = 20_000;

    public static bool IsAvailable => CppClipper.IsAvailable;

    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Random_offsets_give_the_same_points_as_the_original_or_better_ones()
    {
        int corrected = 0;

        RandomRun.Compare(output, "POLYKERF_OFFSET_SETS", ShortRun, RandomInput.CreateOffset,
            input => OffsetComparison.FindDifference(input, () => Interlocked.Increment(ref corrected)), OffsetComparison.Smaller);

        output.WriteLine($"{corrected} of them differ because PolyKerf corrects the original.");
    }

    /// <summary>The comparison would mean little if most of its offsets came out empty.</summary>
    [Fact]
    public void Random_offsets_are_of_every_kind()
    {
        var results = Enumerable.Range(0, 4_000).AsParallel()
            .Select(number => (Input: RandomInput.CreateOffset(number), Result: OffsetComparison.Run(RandomInput.CreateOffset(number))))
            .ToList();
        int refused = results.Count(r => r.Result is null), empty = results.Count(r => r.Result is { Length: 2 });

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{results.Count} offsets, {empty} of them empty and {refused} refused."));
        Assert.InRange(refused, 1, results.Count / 10);
        Assert.InRange(empty, 1, results.Count / 2);

        foreach (JoinType join in Enum.GetValues<JoinType>())
        foreach (EndType end in Enum.GetValues<EndType>())
            Assert.Contains(results, r => r.Result is { Length: > 2 } && r.Input.Groups.Any(g => g.JoinType == join && g.EndType == end));
    }

    /// <summary>The cases include shapes that cross themselves, and the deltas go from next to nothing to more than the
    /// shapes can take.</summary>
    [Theory]
    [InlineData("Offsets.txt")]
    [InlineData("CppTests.txt")]
    [InlineData("Polygons.txt")]
    [InlineData("PolytreeHoleOwner.txt")]
    public void Every_case_gives_the_same_points_as_the_original_or_better_ones(string fileName)
    {
        Assert.SkipUnless(CppClipper.IsAvailable, CppClipper.SkipReason);
        int compared = 0, corrected = 0;

        foreach (ClipCase test in ClipFile.Load(fileName).Where(c => c.Subjects.Count > 0))
        {
            double size = test.Subjects.Max(p => p.Max(pt => (double)pt.X)) - test.Subjects.Min(p => p.Min(pt => (double)pt.X));
            double[] deltas = [0.1, 0.5, 1, 2.5, size / 50, size / 5, 2 * size];

            foreach (JoinType join in Enum.GetValues<JoinType>())
            foreach (EndType end in Enum.GetValues<EndType>())
            foreach (double delta in end == EndType.Polygon ? deltas.Concat(deltas.Select(d => -d)) : deltas)
            foreach (double arcTolerance in join == JoinType.Round || end == EndType.Round ? new[] { 0, delta / 40 } : [0])
            {
                // the other kinds are only there for completeness, and large cases take long
                if (test.Subjects.Sum(p => p.Length) > 300 && (join != JoinType.Round || end != EndType.Polygon)) continue;

                var input = new OffsetInput([new OffsetPaths(test.Subjects, join, end)], delta, ArcTolerance: Math.Abs(arcTolerance));
                string? difference = OffsetComparison.FindDifference(input, () => corrected++);
                Assert.True(difference is null, $"{fileName} {test.Number}, {join} {end} {delta}: {difference}");
                compared++;
            }
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{fileName}: {compared} offsets compared with C++, {corrected} corrected."));
        Assert.NotEqual(0, compared);
    }
}
