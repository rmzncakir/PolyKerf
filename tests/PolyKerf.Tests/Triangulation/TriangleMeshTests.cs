using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PolyKerf.Tests.Triangulation;

public class TriangleMeshTests
{
    /// <summary>All of these points lie on one circle, so any triangles between them will do. Rounding alone would have some
    /// diagonals swapped back and forth until the limit stops it.</summary>
    [Fact]
    public void Rounding_does_not_swap_diagonals()
    {
        // each prime that's the sum of two squares turns the points by its angle, both ways, which keeps them whole numbers
        IEnumerable<(long X, long Y)> circle = [(1, 0), (0, 1), (-1, 0), (0, -1)];

        foreach ((int p, int q) in new[] { (2, 1), (3, 2), (4, 1), (5, 2), (6, 1), (5, 4) })
        {
            long r = (p * p) + (q * q), cos = (p * p) - (q * q), sin = 2 * p * q;
            circle = circle.SelectMany(pt => new[]
            {
                (pt.X * r, pt.Y * r),
                ((pt.X * cos) - (pt.Y * sin), (pt.X * sin) + (pt.Y * cos)),
                ((pt.X * cos) + (pt.Y * sin), (pt.Y * cos) - (pt.X * sin)),
            });
        }

        Point64[] points = [.. circle.Distinct().Order().Select(pt => new Point64(pt.X, pt.Y))];
        var mesh = new TriangleMesh(points);

        Assert.Equal(2_916, points.Length);
        Assert.True(mesh.Build());
        mesh.Improve();
        Assert.Equal(0, mesh.Swaps);
    }
}
