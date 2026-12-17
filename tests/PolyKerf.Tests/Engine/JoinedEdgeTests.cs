using System;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

/// <summary>Two edges that run on from a point, where the engine joins the rings that they lead. If the region between
/// them isn't filled, the original links their ends past the point, so a gap that ends there is filled.</summary>
public class JoinedEdgeTests
{
    // a gap more than two units high is kept
    private static readonly ClipInput[] Kept =
    [
        // on a 0 to 50 grid with four decimals: 0.0004 wide at its widest and 1.07 in area
        RandomInput.Scale(new ClipInput(ClipType.Xor, FillRule.NonZero,
            [[(26, 50), (24, 23), (28, 75)]], [], [[(73, 24), (50, 13), (23, 23)], [(5, 5), (5, 46), (80, 63)]]), 10_000),

        // 2.19 high
        new(ClipType.Xor, FillRule.Positive,
            [[(34, 10), (2, 10), (15, 10), (24, 3), (37, 44)]], [],
            [[(30, 33), (36, 14), (18, 38), (26, 11)], [(33, 15), (24, 38), (1, 12), (44, 12), (7, 48)]]),

        // 2.58 high
        new(ClipType.Xor, FillRule.NonZero,
            [[(1, 44), (33, 42), (20, 14), (35, 40)]], [],
            [[(2, 25), (10, 21), (20, 21), (28, 8), (22, 27)], [(12, 15), (42, 15), (40, 43), (30, 43), (24, 24)]]),

        // close to 2^43, where the limit is still two units
        new(ClipType.Xor, FillRule.NonZero,
            [[(3, 8), (0, 0), (6871947673600, 6)], [(6871947673603, 6), (6871947673603, 18), (1, 3)]], [],
            [[(6871947673600, 10), (1, 10), (6871947673601, 16), (1, 1)]]) { PreserveCollinear = true },
    ];

    // a gap that rounding can have made is filled as in the original, where keeping it would be wrong
    private static readonly ClipInput[] Filled =
    [
        // 1.40 high
        new(ClipType.Xor, FillRule.Positive,
            [
                [(30, 39), (4, 12), (19, 12), (17, 5), (37, 19)],
                [(23, 11), (49, 5), (31, 19), (13, 50), (0, 50), (20, 23), (38, 47), (40, 34)],
                [(28, 7), (36, 16), (6, 48), (40, 48), (13, 14), (45, 27)],
            ],
            [], [[(9, 24), (0, 33), (50, 19), (8, 2), (34, 46), (32, 46)]]),

        // 1.39 high
        new(ClipType.Xor, FillRule.NonZero,
            [
                [(35, 7), (28, 42), (49, 42), (42, 49), (1, 6), (36, 42), (4, 45), (47, 11)], [(3, 9), (23, 38), (25, 39)],
                [(2, 37), (17, 17), (14, 17)],
            ],
            [],
            [
                [(21, 29), (7, 27), (22, 27), (9, 41)], [(18, 41), (48, 0), (8, 1)],
                [(0, 36), (0, 14), (37, 42), (17, 3), (49, 3), (31, 8)],
            ]),

        // close to 2^61, where the crossings move by hundreds of units, so the limit grows with the coordinates
        new(ClipType.Xor, FillRule.Negative,
            [
                [(280043900625965108, -24687832131500272), (-2265101994689384479, 24687832131500272), (-2265101994689384456, 24687832131500275)],
                [(280043900625964659, -24687832131500276), (160866136613270589, 5), (280043900625964680, -24687832131500273)],
            ],
            [],
            [
                [(280043900625964964, -24687832131500276), (280043900625964669, -24687832131500271), (160866136613270567, 2)],
                [(280043900625964890, -24687832131500273), (160866136613271192, -3), (160866136613270971, 2)],
            ]) { PreserveCollinear = true },
    ];

    public static TheoryData<int> KeptNumbers => [.. Enumerable.Range(0, Kept.Length)];

    public static TheoryData<int> FilledNumbers => [.. Enumerable.Range(0, Filled.Length)];

    [Fact]
    public void Gap_keeps_the_area_right()
    {
        ClipInput input = Kept[0];
        (double expected, double perimeter) = FaceArea.Measure(input);

        // the gap is larger than the error that rounding can make
        Assert.InRange((0.71 * perimeter) + 1, 0, 1.07e8 / 2);

        if (CppClipper.IsAvailable)
        {
            // so the comparison of areas finds the original's error
            Paths64 original = ClipInput.ToPaths64(ResultCheck.GetPaths(CppClipper.Run(input).Closed));
            Assert.True(Math.Abs(Geometry.Area(original) - expected) > AreaComparisonTests.GetLimit(perimeter, original));
        }

        foreach (bool isReversed in new[] { false, true })
        {
            ClipInput source = input with { ReverseSolution = isReversed };

            foreach (long[] result in new[] { EngineComparison.Run(source).Closed, EngineComparison.RunTree(source).Closed })
                Assert.Equal(expected, Math.Abs(Geometry.Area(ClipInput.ToPaths64(ResultCheck.GetPaths(result)))), (0.71 * perimeter) + 1);
        }
    }

    [Theory]
    [MemberData(nameof(KeptNumbers))]
    public void Gap_is_kept(int number)
    {
        Assert.SkipUnless(CppClipper.IsAvailable, CppClipper.SkipReason);
        ClipInput input = Kept[number];

        // if this fails, the original has been corrected too
        Assert.InRange(ResultCheck.Compare(input, EngineComparison.Run(input).Closed, CppClipper.Run(input).Closed), 0.95, 1);
        Assert.InRange(ResultCheck.Compare(input, EngineComparison.RunTree(input).Closed, CppClipper.RunTree(input).Closed), 0.95, 1);
    }

    [Theory]
    [MemberData(nameof(FilledNumbers))]
    public void Gap_that_rounding_can_have_made_is_filled(int number)
    {
        Assert.SkipUnless(CppClipper.IsAvailable, CppClipper.SkipReason);
        ClipInput input = Filled[number];

        Assert.Equal(CppClipper.Run(input).Closed, EngineComparison.Run(input).Closed);
        Assert.Equal(CppClipper.RunTree(input).Closed, EngineComparison.RunTree(input).Closed);
    }
}
