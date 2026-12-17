using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Triangulation;

/// <summary>Counts how often the algorithm fails or is wrong, and checks that it does exactly what the original does.</summary>
public class TriangulateSurvey(ITestOutputHelper output)
{
    private static int Count => int.TryParse(Environment.GetEnvironmentVariable("POLYKERF_TRIANGLE_SETS"),
        CultureInfo.InvariantCulture, out int value) ? value : 5_000;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parts(bool useDelaunay) => Survey("parts", PartShapes.Create, PartShapes.Kinds, useDelaunay);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unions_of_random_polygons(bool useDelaunay) => Survey("random unions", number =>
    {
        // half on a coarse grid with many points in common, half of every kind
        ClipInput input = number % 2 == 0 ? RandomInput.CreateOnGrid(number) : RandomInput.Create(number);
        return Clipper.Union(ClipInput.ToPaths64(input.Subjects), ClipInput.ToPaths64(input.Clips), input.FillRule);
    }, 2, useDelaunay);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Raw_random_polygons(bool useDelaunay) => Survey("raw random", number =>
        ClipInput.ToPaths64([.. RandomInput.Create(number).Subjects]), 1, useDelaunay);

    private void Survey(string name, Func<long, Paths64> create, int kinds, bool useDelaunay)
    {
        var found = new ConcurrentBag<(string What, long Number, int Points, long Steps)>();
        int compared = 0, different = 0;

        Parallel.For(0, Count, FaceArea.Workers, number =>
        {
            Paths64 paths = create(number);
            int points = paths.Sum(path => path.Count);
            var triangles = new Paths64();
            var triangulator = new Triangulator(useDelaunay);
            TriangulateResult result = triangulator.Execute(paths, triangles);
            string what = result.ToString();

            if (triangulator.Failure is { } failure) what += ": " + failure;

            // the original would never return
            if (CppTriangulation.IsAvailable && triangulator.Failure != "too many steps")
            {
                (int cpp, long[] cppTriangles) = CppTriangulation.Run(ToPairs(paths), useDelaunay);
                bool isSame = cpp == CppTriangulation.Broken
                    ? triangulator.Failure is not null
                    : cpp == (int)result && cppTriangles.AsSpan().SequenceEqual(CppClipper.Pack(ToPairs(triangles)));

                Interlocked.Increment(ref compared);

                if (!isSame) Interlocked.Increment(ref different);
            }

            string? error = result is TriangulateResult.Success ? TriangleCover.FindError(paths, triangles) : null;
            if (error is not null)
            {
                double expected = Math.Abs(Geometry.Area(paths)), perimeter = paths.Sum(Perimeter);

                // an edge that moved to a point beside it changes the area by no more than this
                what += Math.Abs(Geometry.Area(triangles) - expected) <= perimeter ? ", off by rounding" : ", WRONG";
            }

            // a straight part has edges along the axes, so holes often begin at the same Y
            bool isStraight = paths.Exists(path => path.Where((pt, i) =>
                path[(i + 1) % path.Count] is var next && (pt.X == next.X) != (pt.Y == next.Y)).Any());
            what += (isStraight ? ", straight" : "") + (TriangleCover.HasCrossing(paths) ? ", edges cross" : "");
            found.Add((what, number, points, triangulator.Steps));
        });

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{name}, Delaunay {useDelaunay}: {Count} inputs, {compared} compared with C++, {different} differ"));

        foreach (IGrouping<string, (string What, long Number, int Points, long Steps)> group in found.GroupBy(f => f.What).OrderByDescending(g => g.Count()))
        {
            string examples = string.Join(' ', group.OrderBy(f => (f.Points, f.Number)).Take(4)
                .Select(f => $"{f.Number}({f.Points} points)"));
            string byKind = string.Join('/', Enumerable.Range(0, kinds).Select(k => group.Count(f => f.Number % kinds == k)));
            double steps = group.Max(f => (double)f.Steps / Math.Max(f.Points, 1));
            output.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{group.Count(),7} {100.0 * group.Count() / Count,7:F3}%  {group.Key}  [by kind {byKind}; at most {steps:F1} steps a point]  {examples}"));
        }

        Assert.Equal(0, different);
    }

    private static double Perimeter(Path64 path) =>
        path.Select((pt, i) => Math.Sqrt(Geometry.DistanceSqr(pt, path[(i + 1) % path.Count]))).Sum();

    private static List<(long X, long Y)[]> ToPairs(Paths64 paths) =>
        paths.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray()).ToList();
}
