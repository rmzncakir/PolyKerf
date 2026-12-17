using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace PolyKerf.Tests;

public class ThreadTests
{
    // Each thread works on the same path objects, so a function that changed its input would also fail this.
    [Fact]
    public void Static_functions_give_the_same_results_on_several_threads()
    {
        var random = new Random(17);
        Paths64[] inputs = Enumerable.Range(0, 32).Select(_ => CrossingPolygons(random)).ToArray();
        PathsD[] scaled = inputs.Select(paths => new PathsD(paths.Select(p => new PathD(p.Select(pt =>
            new PointD(pt.X / 100.0, pt.Y / 100.0)))))).ToArray();
        string[] expected = inputs.Select((paths, i) => Run(paths, scaled[i])).ToArray();
        var actual = new string[8 * inputs.Length];

        Parallel.For(0, actual.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 },
            i => actual[i] = Run(inputs[i % inputs.Length], scaled[i % inputs.Length]));

        for (int i = 0; i < actual.Length; i++) Assert.Equal(expected[i % inputs.Length], actual[i]);
    }

    private static string Run(Paths64 paths, PathsD scaled)
    {
        Paths64 union = Clipper.Union(paths, FillRule.NonZero);
        Paths64 difference = Clipper.Difference(new Paths64 { paths[0] }, new Paths64 { paths[1] }, FillRule.EvenOdd);
        Paths64 inflated = Clipper.InflatePaths(paths, 7, JoinType.Round, EndType.Polygon);
        Paths64 sum = Minkowski.Sum(paths[0], paths[1], true);
        PathsD shrunk = Clipper.InflatePaths(scaled, -0.05, JoinType.Miter, EndType.Polygon);
        TriangulateResult result = Clipper.Triangulate(union, out Paths64 triangles);

        return string.Join(" | ", Text(union), Text(difference), Text(inflated), Text(sum), Text(shrunk), result,
            Text(triangles));
    }

    private static string Text(Paths64 paths) => string.Join(";", paths.Select(p =>
        string.Join(" ", p.Select(pt => string.Create(CultureInfo.InvariantCulture, $"{pt.X},{pt.Y}")))));

    private static string Text(PathsD paths) => string.Join(";", paths.Select(p =>
        string.Join(" ", p.Select(pt => string.Create(CultureInfo.InvariantCulture, $"{pt.x:R},{pt.y:R}")))));

    private static Paths64 CrossingPolygons(Random random)
    {
        var paths = new Paths64();

        for (int i = 0; i < 3; i++)
        {
            int count = random.Next(3, 12);
            paths.Add(new Path64(Enumerable.Range(0, count).Select(_ => new Point64(random.Next(1000), random.Next(1000)))));
        }

        return paths;
    }
}
