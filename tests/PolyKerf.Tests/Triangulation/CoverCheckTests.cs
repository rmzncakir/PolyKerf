using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PolyKerf.Tests.Triangulation;

/// <summary>The check that a triangulation must pass before it's returned, with cases it must accept and cases it must
/// refuse.</summary>
public class CoverCheckTests
{
    private static readonly Path64 Square = Make((0, 0), (10, 0), (10, 10), (0, 10));
    private static readonly Path64 Lower = Make((0, 0), (10, 0), (10, 10));
    private static readonly Path64 Upper = Make((0, 0), (10, 10), (0, 10));
    private static readonly Path64 Extra = Make((20, 0), (30, 0), (30, 10));

    [Fact]
    public void Two_halves_cover_a_square_either_way_round()
    {
        Paths64 halves = [Lower, Upper];

        Assert.True(CoverCheck.Covers([Square], halves));
        Assert.True(CoverCheck.Covers([Reverse(Square)], halves));
    }

    /// <summary>Sides 0 to 5 are those of the two halves, 6 to 9 the edges of the square, each from the point before.</summary>
    [Fact]
    public void Pairs_are_checked_rather_than_believed()
    {
        Paths64 halves = [Lower, Upper];

        Assert.True(CoverCheck.Covers([Square], halves, [7, 8, 3, 2, 9, 6, 5, 0, 1, 4]));
        Assert.True(CoverCheck.Covers([Square], halves, [-1, -1, 3, 2, -1, -1, -1, -1, -1, -1]));

        // a side with the wrong edge, pairs that don't agree, a side with itself, too few
        Assert.False(CoverCheck.Covers([Square], halves, [8, 7, 3, 2, 9, 6, 5, 1, 0, 4]));
        Assert.False(CoverCheck.Covers([Square], halves, [7, 8, 3, 2, 9, 6, 5, 0, 1, 2]));
        Assert.False(CoverCheck.Covers([Square], halves, [0, 8, 3, 2, 9, 6, 5, -1, 1, 4]));
        Assert.False(CoverCheck.Covers([Square], halves, [7, 8, 3, 2, 9, 6, 5, 0, 1]));

        // one past the last
        Assert.False(CoverCheck.Covers([Square], halves, [10, 8, 3, 2, 9, 6, 5, -1, 1, 4]));

        // pairs must name each other: three sides of the last triangle name edges of the square that don't name them
        Assert.False(CoverCheck.Covers([Square], [Lower, Upper, Lower], [-1, -1, 3, 2, -1, -1, 9, 10, 11, -1, -1, -1, -1]));

        // two sides that run the same way don't cancel, even with nothing else to count
        Assert.False(CoverCheck.Covers([], [Lower, Lower], [3, 4, 5, 0, 1, 2]));

        // sides that follow each other, so that only one end is the same
        Assert.False(CoverCheck.Covers([], halves, [1, 0, 3, 2, 5, 4]));

        // two triangles that touch at a corner, where a side of each is paired with the other's edge from there
        Paths64 touching = [Lower, Make((0, 0), (-10, 0), (-10, -10))];
        Assert.True(CoverCheck.Covers(touching, touching, [7, 8, 6, 10, 11, 9, 2, 0, 1, 5, 3, 4]));
        Assert.False(CoverCheck.Covers(touching, touching, [10, 8, 6, 7, 11, 9, 2, 3, 1, 5, 0, 4]));

        // Nor do a side and an edge that run opposite ways but count opposite ways too: the first path turns the other way
        // from the area of both.
        Paths64 paths = [Make((0, 0), (10, 10), (10, 0)), Make((20, 0), (40, 0), (40, 20), (20, 20))];
        Paths64 triangles = [Lower, Make((20, 0), (40, 0), (40, 20)), Make((20, 0), (40, 20), (20, 20))];
        Assert.False(CoverCheck.Covers(paths, triangles, [9, 11, 10, 13, 14, 6, 5, 15, 12, 0, 2, 1, 8, 3, 4, 7]));
    }

    /// <summary>Two edges of the paths may be a pair too, like the one two squares share.</summary>
    [Fact]
    public void Edges_of_the_paths_can_cancel_each_other()
    {
        Path64 right = Make((10, 0), (20, 0), (20, 10), (10, 10)), far = Make((30, 0), (40, 0), (40, 10));
        Paths64 triangles = [Lower, Upper, Make((10, 0), (20, 0), (20, 10)), Make((10, 0), (20, 10), (10, 10))];

        // the shared edge is the third of the square, and the first of the other, from its last point
        Assert.True(CoverCheck.Covers([Square, right], triangles, MakePairs(20, 14, 16)));
        Assert.True(CoverCheck.Covers([right, Square], triangles, MakePairs(20, 12, 18)));
        Assert.True(CoverCheck.Covers([far, right, Square], [.. triangles, far], MakePairs(26, 18, 24)));
        Assert.True(CoverCheck.Covers([far, Square, right], [.. triangles, far], MakePairs(26, 20, 22)));

        // others, and the same edge twice
        Assert.False(CoverCheck.Covers([Square, right], triangles, MakePairs(20, 14, 17)));
        Assert.False(CoverCheck.Covers([Square, Square], [Lower, Upper, Lower, Upper], MakePairs(20, 14, 18)));
    }

    /// <summary>The triangle's top is moved so that its sides start and end as far along their lines as the polygon's edges
    /// do, and only the directions of the lines tell them apart.</summary>
    [Fact]
    public void Lines_that_differ_in_direction_only_are_not_the_same()
    {
        Assert.False(CoverCheck.Covers([Make((0, 0), (4, 0), (2, 2))], [Make((0, 0), (4, 0), (2, 1))]));
        Assert.False(CoverCheck.Covers([Make((0, 0), (1, 1), (0, 4))], [Make((0, 0), (1, 2), (0, 4))]));
    }

    public static TheoryData<string, Paths64> Wrong => new()
    {
        { "one half", [Lower] },
        { "one half twice", [Lower, Lower] },
        { "the other diagonal as well", [Lower, Upper, Make((10, 0), (10, 10), (0, 10)), Make((0, 0), (10, 0), (0, 10))] },
        { "one half turned the other way", [Lower, Make((0, 0), (0, 10), (10, 10))] },
        { "a flat one", [Lower, Upper, Make((0, 0), (5, 5), (10, 10))] },
        { "four points", [Square] },
        { "the right area in the wrong place", [Lower, Make((10, 0), (20, 0), (20, 10))] },
        { "one more, and the same turned the other way", [Lower, Upper, Extra, Reverse(Extra)] },
        { "none", [] },
    };

    [Theory]
    [MemberData(nameof(Wrong))]
    public void What_does_not_cover_the_square_exactly_fails(string name, Paths64 triangles)
    {
        Assert.False(CoverCheck.Covers([Square], triangles), name);
    }

    /// <summary>The two edges along the bottom cancel the square's one edge there piece by piece.</summary>
    [Fact]
    public void A_point_on_an_edge_splits_it()
    {
        Paths64 triangles = [Make((0, 0), (5, 0), (0, 10)), Make((5, 0), (10, 0), (10, 10)), Make((5, 0), (10, 10), (0, 10))];

        Assert.True(CoverCheck.Covers([Square], triangles));

        // split at two points
        triangles = [Make((0, 0), (4, 0), (0, 10)), Make((4, 0), (5, 0), (0, 10)), .. triangles.Skip(1)];
        Assert.True(CoverCheck.Covers([Square], triangles));

        // the first reaches past where the others begin
        triangles = [Make((0, 0), (5, 0), (0, 10)), Make((4, 0), (10, 0), (10, 10)), Make((4, 0), (10, 10), (0, 10))];
        Assert.False(CoverCheck.Covers([Square], triangles));
    }

    [Fact]
    public void A_hole_stays_empty()
    {
        Paths64 paths = [Make((0, 0), (30, 0), (30, 30), (0, 30)), Make((10, 10), (10, 20), (20, 20), (20, 10))];

        Assert.Equal(TriangulateResult.Success, Clipper.Triangulate(paths, out Paths64 triangles));
        Assert.True(CoverCheck.Covers(paths, triangles));

        for (int i = 0; i < triangles.Count; i++) Assert.False(CoverCheck.Covers(paths, [.. triangles.Where((_, j) => j != i)]));

        Paths64 hole = [Make((10, 10), (20, 10), (20, 20)), Make((10, 10), (20, 20), (10, 20))];
        Assert.False(CoverCheck.Covers(paths, [.. triangles, .. hole]));
        Assert.False(CoverCheck.Covers([paths[0]], triangles));
    }

    /// <summary>Paths with no inside add nothing, and the same edge there and back cancels.</summary>
    [Fact]
    public void Flat_paths_and_repeated_points_change_nothing()
    {
        Paths64 halves = [Lower, Upper];
        Path64 twice = Make((0, 0), (10, 0), (10, 0), (10, 10), (0, 10), (0, 10));
        Paths64 paths = [twice, Make((20, 0), (40, 0), (30, 0)), Make((5, 5)), []];

        Assert.True(CoverCheck.Covers(paths, halves));
    }

    [Fact]
    public void Coordinates_may_be_as_large_as_allowed()
    {
        const long max = Geometry.MaxCoord;
        Paths64 paths = [Make((-max, -max), (max, -max), (max, max), (-max, max))];
        Paths64 halves = [Make((-max, -max), (max, -max), (max, max)), Make((-max, -max), (max, max), (-max, max))];

        Assert.True(CoverCheck.Covers(paths, halves));
        Assert.False(CoverCheck.Covers(paths, [halves[0], Make((-max, -max), (max, max), (-max, max - 1))]));
        Assert.True(CoverCheck.WindsWrong([.. paths, .. paths], new(-max, -max), new(max, -max), new(max, max)));
        Assert.True(CoverCheck.Cross([Make((-max, -max), (max, max), (max, -max), (-max, max))], new(-max, -max), new(max, max),
            new(max, -max), new(-max, max)));
    }

    [Fact]
    public void Only_edges_of_the_input_that_cross_prove_it_crosses()
    {
        Paths64 bowTie = [Make((0, 0), (10, 10), (10, 0), (0, 10))];

        Assert.True(CoverCheck.Cross(bowTie, new(0, 0), new(10, 10), new(10, 0), new(0, 10)));
        Assert.True(CoverCheck.Cross(bowTie, new(10, 10), new(0, 0), new(0, 10), new(10, 0)));

        // edges that meet at an end, or that aren't both the input's
        Assert.False(CoverCheck.Cross(bowTie, new(0, 0), new(10, 10), new(10, 10), new(10, 0)));
        Assert.False(CoverCheck.Cross([Square], new(0, 0), new(10, 10), new(10, 0), new(0, 10)));
        Assert.False(CoverCheck.Cross([Square], new(0, 0), new(10, 0), new(5, -5), new(5, 5)));
        Assert.False(CoverCheck.Cross([Square], new(5, -5), new(5, 5), new(0, 0), new(10, 0)));

        // a point on the inside of another edge, and edges along one line
        Paths64 touching = [Square, Make((5, 0), (8, -5), (2, -5))];
        Assert.False(CoverCheck.Cross(touching, new(0, 0), new(10, 0), new(2, -5), new(5, 0)));
        Assert.False(CoverCheck.Cross(touching, new(2, -5), new(5, 0), new(0, 0), new(10, 0)));
        Paths64 along = [Square, Make((5, 0), (15, 0), (15, -5))];
        Assert.False(CoverCheck.Cross(along, new(0, 0), new(10, 0), new(5, 0), new(15, 0)));
    }

    [Fact]
    public void Only_a_point_wound_around_twice_or_the_wrong_way_proves_bad_winding()
    {
        Path64 inner = Make((2, 2), (8, 2), (8, 8), (2, 8));
        Paths64 twice = [Square, inner];

        Assert.True(CoverCheck.WindsWrong(twice, new(2, 2), new(8, 2), new(8, 8)));
        Assert.False(CoverCheck.WindsWrong(twice, new(0, 0), new(2, 2), new(10, 0)));

        // nothing winds around a hole, while a polygon outside that's turned the wrong way winds -1 times
        Paths64 holes = [Square, Reverse(inner), Make((20, 0), (20, 5), (25, 5), (25, 0))];
        Assert.False(CoverCheck.WindsWrong(holes, new(2, 2), new(8, 2), new(8, 8)));
        Assert.True(CoverCheck.WindsWrong(holes, new(20, 0), new(25, 0), new(25, 5)));

        // the middle on an edge
        Assert.False(CoverCheck.WindsWrong(twice, new(2, 2), new(8, 2), new(5, 2)));

        // The middle is on a path whose points lie on one line, which winds around nothing and is left out.
        Paths64 flat = [Make((0, 0), (4, 0), (4, 4), (0, 4)), Make((8, 3), (8, 2), (5, 2)), Make((7, 1), (7, 5), (7, 5))];
        Assert.True(CoverCheck.WindsWrong(flat, new(5, 2), new(8, 2), new(8, 3)));
        Assert.True(CoverCheck.WindsWrong([.. flat, Make((6, 2), (6, 2))], new(5, 2), new(8, 2), new(8, 3)));
        Assert.False(CoverCheck.WindsWrong([.. flat, Make((7, 1), (7, 5), (6, 5))], new(5, 2), new(8, 2), new(8, 3)));

        // the same for polygons turned the other way
        Paths64 turned = [.. twice.Select(Reverse)];
        Assert.True(CoverCheck.WindsWrong(turned, new(2, 2), new(8, 2), new(8, 8)));
        Assert.False(CoverCheck.WindsWrong(turned, new(0, 0), new(2, 2), new(10, 0)));

        // an empty path, and areas that cancel, which count as positive
        Assert.True(CoverCheck.WindsWrong([.. twice, []], new(2, 2), new(8, 2), new(8, 8)));
        Paths64 both = [Square, Make((20, 0), (20, 10), (30, 10), (30, 0))];
        Assert.False(CoverCheck.WindsWrong(both, new(0, 0), new(10, 0), new(10, 10)));
        Assert.True(CoverCheck.WindsWrong(both, new(20, 0), new(30, 0), new(30, 10)));
    }

    /// <summary>On a coarse grid, the middle is often level with points of the paths. The angles the edges turn through, seen
    /// from the middle, give the same winding number another way.</summary>
    [Fact]
    public void Winding_agrees_with_the_angles()
    {
        var random = new Random(1);
        int compared = 0, wrong = 0;

        for (int round = 0; round < 5_000; round++)
        {
            Paths64 paths = [MakeRandom(5), MakeRandom(4)];
            Path64 triangle = MakeRandom(3);
            long x = triangle.Sum(pt => pt.X), y = triangle.Sum(pt => pt.Y);
            double angle = 0, area = 0;
            bool isOnEdge = false;

            foreach (Path64 path in paths)
            {
                for (int i = 0; i < path.Count; i++)
                {
                    Point64 p = path[i], q = path[(i + 1) % path.Count];
                    long px = (3 * p.X) - x, py = (3 * p.Y) - y, qx = (3 * q.X) - x, qy = (3 * q.Y) - y;
                    long cross = (px * qy) - (py * qx), dot = (px * qx) + (py * qy);

                    isOnEdge |= cross == 0 && dot <= 0;
                    angle += Math.Atan2(cross, dot);
                    area += (p.X * q.Y) - (p.Y * q.X);
                }
            }

            if (isOnEdge) continue;

            double winding = Math.Round(angle / Math.Tau);
            bool expected = winding != 0 && winding != (area < 0 ? -1 : 1);

            Assert.True(expected == CoverCheck.WindsWrong(paths, triangle[0], triangle[1], triangle[2]), $"Round {round}");
            compared++;
            if (expected) wrong++;
        }

        Assert.InRange(compared, 3_000, 5_000);
        Assert.InRange(wrong, 100, 3_000);

        Path64 MakeRandom(int count) =>
            [.. Enumerable.Range(0, count).Select(_ => new Point64(random.Next(6), random.Next(6)))];
    }

    // no pairs but one
    private static int[] MakePairs(int count, int first, int second)
    {
        int[] pairs = [.. Enumerable.Repeat(-1, count)];
        (pairs[first], pairs[second]) = (second, first);
        return pairs;
    }

    private static Path64 Make(params (long X, long Y)[] points) => [.. points.Select(pt => new Point64(pt.X, pt.Y))];

    private static Path64 Reverse(Path64 path) => [.. Enumerable.Reverse(path)];
}
