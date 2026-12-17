using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

/// <summary>Checks unions with many coincident edges face by face against an independent calculation.</summary>
public class PartUnionTests(ITestOutputHelper output)
{
    /// <summary>Set to compare more inputs than the short run does.</summary>
    private const string CountVariable = "POLYKERF_PARTS_SETS";

    // a circle of this radius has room between edges that rounding moved by up to a unit
    private const double MinRadius = 2;

    [Fact]
    public void Union_of_the_differences_of_convex_parts_covers_what_it_should()
    {
        int count = int.TryParse(Environment.GetEnvironmentVariable(CountVariable), CultureInfo.InvariantCulture,
            out int value) ? value : 1_000;
        var missing = new ConcurrentBag<(double Area, long Number)>();
        var extra = new ConcurrentBag<(double Area, long Number)>();
        long compared = 0, polygons = 0, faces = 0, holes = 0;

        Parallel.For(0, count, FaceArea.Workers, number =>
        {
            ClipInput input = PartPair.Create(number);
            List<(long X, long Y)[]> solution = Solve(input);
            (double missed, double added, int compare) = FaceArea.Compare(input, solution, MinRadius);

            if (missed > 0) missing.Add((missed, number));
            if (added > 0) extra.Add((added, number));

            Interlocked.Increment(ref compared);
            Interlocked.Add(ref polygons, input.Subjects.Count);
            Interlocked.Add(ref faces, compare);
            Interlocked.Add(ref holes, solution.Count - 1);
        });

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{compared} unions compared, of {polygons} polygons with {faces} faces and {holes} holes: " +
            $"{missing.Count} miss something, {extra.Count} have too much."));
        Show("missing", missing);
        Show("extra", extra);

        Assert.Empty(missing);
        Assert.Empty(extra);
        Assert.Equal(count, compared);
        Assert.InRange(holes, count / 10, long.MaxValue); // without holes there is nothing to fill by mistake
    }

    /// <summary>The comparison finds both kinds of error when they're there.</summary>
    [Fact]
    public void Comparison_by_faces_finds_errors()
    {
        // two inputs that the original fills a hole of
        foreach (long number in new[] { 187485L, 8859L })
        {
            ClipInput input = RandomInput.Scale(RandomInput.CreateOnGrid(number), 10_000);
            Assert.True(FaceArea.Compare(input, Solve(input), MinRadius) is (0, 0, _));

            if (!CppClipper.IsAvailable) continue;

            Assert.True(FaceArea.Compare(input, ResultCheck.GetPaths(CppClipper.Run(input).Closed), MinRadius) is (0, > 0, _));
        }

        // a result without its holes, then one without anything
        ClipInput union = Enumerable.Range(0, 100).Select(n => PartPair.Create(n)).First(i => Solve(i).Count > 1);
        Assert.True(FaceArea.Compare(union, Solve(union).Where(p => Geometry.Area(ClipInput.ToPaths64([p])) > 0).ToList(), MinRadius) is (0, > 0, _));
        Assert.True(FaceArea.Compare(union, [], MinRadius) is (> 0, 0, _));
    }

    private static List<(long X, long Y)[]> Solve(ClipInput input)
    {
        var clipper = new Clipper64();
        var solution = new Paths64();
        clipper.AddSubject(ClipInput.ToPaths64(input.Subjects));
        clipper.AddClip(ClipInput.ToPaths64(input.Clips));
        Assert.True(clipper.Execute(input.Operation, input.FillRule, solution));
        return solution.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray()).ToList();
    }

    private void Show(string what, ConcurrentBag<(double Area, long Number)> errors)
    {
        foreach (IGrouping<long, (double Area, long Number)> kind in errors.GroupBy(e => e.Number % PartPair.Kinds).OrderBy(g => g.Key))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{what}, kind {kind.Key}: {kind.Count()} inputs, {string.Join(' ', kind.OrderByDescending(e => e.Area).Take(10).Select(e => $"{e.Number} ({e.Area:F0})"))}"));
        }
    }
}
