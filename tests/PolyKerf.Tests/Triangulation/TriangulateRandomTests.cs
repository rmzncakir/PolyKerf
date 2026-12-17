using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Triangulation;

/// <summary>Triangulates many random polygons and checks every reported success exactly.</summary>
public class TriangulateRandomTests(ITestOutputHelper output)
{
    // how far a repaired edge can be from where it was, with something extra for a test that uses floating point
    private const double MaxRepair = 2.01;

    private static int Count => int.TryParse(Environment.GetEnvironmentVariable("POLYKERF_TRIANGLE_SETS"),
        CultureInfo.InvariantCulture, out int value) ? value : 5_000;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Triangles_cover_parts(bool useDelaunay)
    {
        Totals totals = Run(PartShapes.Create, useDelaunay);

        Assert.Equal(Count, totals.Success);
    }

    /// <summary>All but a few results of a union can be triangulated. The others can after one more union.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Triangles_cover_unions(bool useDelaunay)
    {
        Totals totals = Run(CreateUnion, useDelaunay);

        // 2 of 400,000 when this was written
        Assert.InRange(totals.Refused, 0, 1 + (Count / 50_000));
        Assert.Equal(0, totals.RefusedAgain);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Triangles_cover_random_polygons_or_they_are_refused(bool useDelaunay)
    {
        Totals totals = Run(number => ClipInput.ToPaths64([.. RandomInput.Create(number).Subjects]), useDelaunay);

        Assert.InRange(totals.Success, Count / 10, Count);
    }

    private static Paths64 CreateUnion(long number)
    {
        // half on a coarse grid with many points in common, half of every kind
        ClipInput input = number % 2 == 0 ? RandomInput.CreateOnGrid(number) : RandomInput.Create(number);
        return Clipper.Union(ClipInput.ToPaths64(input.Subjects), ClipInput.ToPaths64(input.Clips), input.FillRule);
    }

    private Totals Run(Func<long, Paths64> create, bool useDelaunay)
    {
        var errors = new ConcurrentBag<(int Points, string Text)>();
        var totals = new Totals();

        Parallel.For(0, Count, FaceArea.Workers, number =>
        {
            Paths64 paths = create(number);

            if (GetError(paths, useDelaunay, totals, new Random(number)) is { } error)
                errors.Add((paths.Sum(path => path.Count), $"input {number}: {error}"));
        });

        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{Count} inputs: {totals.Success} triangulated, {totals.Repaired} of them repaired and {totals.Thin} with slivers left out. {totals.Refused} refused, and {totals.Huge} with huge coordinates. {totals.Empty} empty."));
        Assert.True(errors.IsEmpty, $"{errors.Count} wrong, for example {errors.OrderBy(e => e.Points).FirstOrDefault().Text}");
        return totals;
    }

    private static string? GetError(Paths64 paths, bool useDelaunay, Totals totals, Random random)
    {
        var triangles = new Paths64();
        var triangulator = new Triangulator(useDelaunay);

        switch (triangulator.Execute(paths, triangles))
        {
            case TriangulateResult.Success:
                Interlocked.Increment(ref totals.Success);
                break;
            case TriangulateResult.NoPolygons:
                Interlocked.Increment(ref totals.Empty);
                return triangles.Count > 0 ? "triangles, but no success"
                    : Clipper.Area(Clipper.Union(paths, FillRule.NonZero)) > paths.Sum(GetLength) * MaxRepair ? "nothing found" : null;
            case TriangulateResult.PathsIntersect:
                return triangles.Count > 0 ? "triangles, but no success" : GetErrorOfRefusal(paths, useDelaunay, totals);
            default:
                return "failed";
        }

        if (triangulator.Repairs > 0) Interlocked.Increment(ref totals.Repaired);
        else if (TriangleCover.FindError(paths, triangles) is null) return null;
        else Interlocked.Increment(ref totals.Thin);

        // Not exactly the polygons any more, but nearly. What is thin is measured from the repaired edges, which can be
        // two units from the input's, and after a repair the rest of the area decides which way the polygons wind. Of
        // the random inputs, only some beyond 2^58 have needed either so far.
        bool isFar = triangulator.Repairs > 0 &&
            paths.Exists(path => path.Exists(pt => Math.Max(Math.Abs(pt.X), Math.Abs(pt.Y)) > 1L << 58));
        return TriangleCover.FindErrorBeyond(paths, triangles, isFar ? 2 * MaxRepair : MaxRepair, random, isFar);
    }

    private static string? GetErrorOfRefusal(Paths64 paths, bool useDelaunay, Totals totals)
    {
        // beyond this the engine's own calculations, which use floating point, are off by more than rounding
        if (paths.Exists(path => path.Exists(pt => Math.Max(Math.Abs(pt.X), Math.Abs(pt.Y)) > 1L << 50)))
        {
            Interlocked.Increment(ref totals.Huge);
            return null;
        }

        Interlocked.Increment(ref totals.Refused);
        Paths64 union = Clipper.Union(paths, FillRule.NonZero);

        if (new Triangulator(useDelaunay).Execute(union, []) is TriangulateResult.PathsIntersect)
            Interlocked.Increment(ref totals.RefusedAgain);

        // polygons that only touch don't change their area when they're united
        return TriangleCover.HasCrossing(paths) || Clipper.Area(union) != Math.Abs(Clipper.Area(paths)) ? null : "refused without a reason";
    }

    private static double GetLength(Path64 path) =>
        path.Select((pt, i) => Math.Sqrt(Geometry.DistanceSqr(pt, path[(i + 1) % path.Count]))).Sum();

    private sealed class Totals
    {
        public int Success;
        public int Repaired;
        public int Thin;
        public int Refused;
        public int RefusedAgain;
        public int Huge;
        public int Empty;
    }
}
