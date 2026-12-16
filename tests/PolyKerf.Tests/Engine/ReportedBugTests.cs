using System;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

/// <summary>Inputs from bug reports against Clipper2 that earlier versions got wrong.</summary>
public class ReportedBugTests
{
    /// <summary>If a ring got into its own list of splits, here the second hole would come after the third.</summary>
    [Fact] // the engine's check for AngusJohnson/Clipper2#987
    public void Tree_keeps_its_order_when_joined_rings_have_splits()
    {
        var input = new ClipInput(ClipType.Xor, FillRule.NonZero,
            [
                [(1, 5), (5, 5), (5, 2), (0, 2)],
                [(0, 2), (0, 3), (4, 3), (4, 2), (5, 2), (5, 4), (1, 4), (1, 2), (2, 2), (2, 4), (3, 2)],
                [(3, 5), (0, 2), (4, 2), (4, 4), (4, 0), (0, 3), (1, 3), (1, 1)],
                [
                    (13, 9), (2, 8), (2, 3), (12, 3), (11, 12), (11, 4), (5, 5), (5, 3), (0, 3), (0, 13), (14, 13), (13, 1),
                    (3, 1),
                ],
                [(7, 11), (7, 3), (0, 3)],
            ],
            [], [], PreserveCollinear: true);

        // the outer with its point and child counts, then its holes, the last one with an island
        long[] expected =
        [
            76, 1, 14, 3, 4, 0, 4, 1, 13, 1, 14, 13, 0, 13, 0, 3, 0, 2, 1, 2, 1, 3, 2, 3, 2, 4, 3, 4, 2, 3, 1, 2,
            3, 0, 2, 8, 5, 8, 2, 5, 3, 0, 11, 7, 7, 5, 11, 4, 13, 0, 4, 3, 5, 3, 5, 5, 7, 5, 7, 8, 11, 9, 13, 9, 11, 8,
            12, 3, 7, 3, 7, 4, 5, 3, 4, 2,
        ];

        Assert.Equal(expected, EngineComparison.RunTree(input).Closed);

        if (CppClipper.IsAvailable) Assert.Equal(expected, CppClipper.RunTree(input).Closed);
    }

    [Fact] // AngusJohnson/Clipper2#1067
    public void Union_of_large_triangles_keeps_its_area()
    {
        var input = new ClipInput(ClipType.Union, FillRule.NonZero,
            [[(-45077288, -27835646), (-45216220, -27853069), (-44996290, -28378125)]], [],
            [
                [(-45943111, -27944226), (-45990276, -27890686), (-46034753, -27840198)],
                [(-44185329, -29939581), (-45679436, -28243538), (-47826654, -25806113)],
                [(-48000000, -29000000), (-44185329, -29939581), (-47826654, -25806113)],
                [(-45679436, -28243538), (-45514581, -27890485), (-45943111, -27944226)],
            ]);

        AssertArea(input, Run(input));
    }

    [Fact] // AngusJohnson/Clipper2#1109
    public void Union_of_thin_triangles_does_not_fill_the_gap_between_them()
    {
        var input = new ClipInput(ClipType.Union, FillRule.NonZero,
            [[(91, 7), (-145, -11), (-141, -15)], [(-28, 75), (-33, 76), (1, 0)], [(-22, 51), (-39, 76), (-25, -2)]],
            [], []);

        Paths64 solution = Run(input);

        Assert.Equal(0, Winding(solution, new Point64(-7, 7)));
        AssertArea(input, solution);
    }

    [Fact] // AngusJohnson/Clipper2#1111
    public void Union_keeps_a_vertex_beside_a_long_flat_edge()
    {
        // the report moves the vertex around below and to the right of its neighbours, at 0,2 and 0,0
        foreach (long x in new long[] { 1, 2, 3, 5, 10, 100, 1000, 100000 })
        {
            foreach (long y in new long[] { 0, -1, -2, -3, -5, -10, -100, -1000, -100000, -10000000 })
            {
                var pt = new Point64(x, y);
                var input = new ClipInput(ClipType.Union, FillRule.Positive,
                    [[
                        (10000000, 3), (0, 2), (x, y), (0, 0), (-20000000, 3), (-20000000, -70000000),
                        (10000000, -70000000),
                    ]], [], []);

                Paths64 solution = Run(input);

                Assert.True(solution.Any(path => path.Contains(pt)), $"{pt} is gone");
                AssertArea(input, solution);
            }
        }
    }

    [Fact] // AngusJohnson/Clipper2#1121
    public void Union_leaves_out_what_lies_between_its_triangles()
    {
        var input = new ClipInput(ClipType.Union, FillRule.NonZero,
            [
                [(770, 160), (0, 2000), (0, 0)],
                [(0, 2000), (0, 1800), (1000, 900)],
                [(1000, 0), (882, 1080), (750, 0)],
            ], [], []);

        Paths64 solution = Run(input);

        Assert.Equal(0, Winding(solution, new Point64(363, 1380)));
        AssertArea(input, solution);
    }

    [Fact] // AngusJohnson/Clipper2#1122
    public void Difference_keeps_what_the_clip_does_not_cover()
    {
        var input = new ClipInput(ClipType.Difference, FillRule.NonZero,
            [[(-503, 4889), (40000, 20000), (34522, 23202), (61000, 41700), (-4000, 3200)]], [],
            [[(63046, 38116), (0, 10000), (-556, 4862)]]);

        Paths64 solution = Run(input);

        Assert.Equal(1, Winding(solution, new Point64(22716, 15000)));
        AssertArea(input, solution);
    }

    [Fact] // AngusJohnson/Clipper2#1123
    public void Xor_of_nearly_equal_polygons_has_no_reversed_contour()
    {
        ClipCase test = ClipFile.Load("CppTests.txt").Single(c => c.Subjects[0].Contains((97542, 3449)));
        var input = new ClipInput(ClipType.Xor, FillRule.EvenOdd, test.Subjects, [], test.Clips);

        Paths64 solution = Run(input);

        Assert.NotEmpty(solution);
        Assert.All(solution, path => Assert.True(Geometry.Area(path) > 0));
        AssertArea(input, solution);
    }

    private static Paths64 Run(ClipInput input) => Clipper.BooleanOp(input.Operation,
        ClipInput.ToPaths64(input.Subjects), ClipInput.ToPaths64(input.Clips), input.FillRule);

    private static void AssertArea(ClipInput input, Paths64 solution)
    {
        (double expected, double perimeter) = FaceArea.Measure(input);
        Assert.InRange(Math.Abs(Geometry.Area(solution) - expected), 0, 0.71 * perimeter + 1);
    }

    private static int Winding(Paths64 paths, Point64 pt) => paths
        .Where(path => Geometry.PointInPolygon(pt, path) == PointInPolygonResult.IsInside)
        .Sum(path => Math.Sign(Geometry.Area(path)));
}
