using System;
using System.Collections.Generic;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

/// <summary>Triangular holes and islands that touch the ring around them at a corner, because rounding moved it there. The
/// original takes them for a product of the rounding and drops them when an input edge goes through them.</summary>
public class SmallLoopTests
{
    // on a 0 to 50 grid, with the triangle that the original drops in units of a ten-thousandth
    private static readonly (ClipInput Input, (long X, long Y)[] Lost)[] Cases =
    [
        Make(ClipType.Union, FillRule.Negative,
            [[(12, 26), (32, 12), (41, 12)]],
            [[(26, 50), (2, 11), (14, 44)], [(43, 31), (1, 4), (18, 37)], [(47, 6), (22, 14), (5, 25)]],
            [(105295, 224985), (93926, 230129), (179999, 369998)]),
        Make(ClipType.Union, FillRule.Negative,
            [[(15, 27), (24, 3), (13, 47)], [(32, 23), (18, 38), (2, 9)], [(38, 31), (16, 2), (1, 39)]],
            [[(18, 10), (16, 48), (23, 39)], [(18, 30), (21, 11), (14, 47)]],
            [(190630, 161654), (195013, 187076), (210000, 110000)]),
        Make(ClipType.Difference, FillRule.Negative,
            [[(6, 14), (27, 50), (47, 12)], [(2, 39), (45, 1), (10, 1), (32, 35)]],
            [[(34, 42), (16, 0), (43, 0)], [(20, 10), (25, 21), (25, 40), (30, 13)]],
            [(203279, 100984), (200000, 100000), (249999, 209998)]),
        Make(ClipType.Union, FillRule.NonZero,
            [[(36, 32), (42, 32), (31, 32), (0, 48), (0, 11), (50, 30)], [(46, 20), (35, 49), (17, 0)]],
            [[(39, 42), (43, 31), (27, 45)]],
            [(417604, 311771), (412452, 325355), (430000, 310000)]),

        // an island
        Make(ClipType.Difference, FillRule.Positive,
            [
                [(49, 40), (22, 28), (49, 11)], [(39, 23), (23, 23), (22, 26), (2, 11), (43, 11)],
                [(16, 28), (36, 23), (11, 36), (25, 3), (48, 3)],
            ],
            [[(38, 9), (8, 37), (20, 31), (20, 14)], [(21, 25), (49, 44), (41, 32)]],
            [(220000, 260000), (207723, 250792), (230000, 230000)]),

        // with a corner of the input inside
        Make(ClipType.Union, FillRule.Negative,
            [[(0, 18), (19, 37), (34, 12)], [(1, 2), (11, 40), (11, 22)]],
            [[(50, 8), (4, 8), (49, 27)], [(5, 20), (9, 12), (8, 26)]],
            [(82703, 165405), (195240, 145546), (40000, 80000)]),
        Make(ClipType.Xor, FillRule.Positive,
            [[(29, 32), (18, 18), (48, 5)], [(46, 10), (14, 1), (41, 47)], [(47, 38), (14, 38), (1, 19), (26, 25), (8, 25)]],
            [[(43, 47), (23, 28), (23, 43)]],
            [(235000, 250000), (80000, 250000), (290000, 320000)]),
        Make(ClipType.Union, FillRule.EvenOdd,
            [[(28, 25), (29, 25), (25, 25), (7, 42)], [(31, 41), (33, 41), (13, 21)]],
            [[(47, 1), (47, 9), (15, 37)], [(25, 35), (31, 23), (44, 12)]],
            [(224667, 304667), (256667, 336667), (310000, 230000)]),
        Make(ClipType.Union, FillRule.Negative,
            [[(35, 45), (41, 45), (47, 16)], [(33, 39), (26, 5), (47, 18)]],
            [[(29, 36), (25, 3), (17, 46), (49, 41)], [(33, 6), (10, 6), (33, 37)]],
            [(283638, 307512), (290000, 360000), (330000, 370000)]),

        // a large hole, which a corner of the ring reaches into
        Make(ClipType.Difference, FillRule.Positive,
            [[(2, 21), (46, 37), (30, 43)], [(31, 8), (24, 29), (10, 21)], [(44, 26), (30, 36), (23, 15)]],
            [[(13, 15), (25, 26), (4, 21)]],
            [(240000, 290000), (281724, 305172), (258333, 235000)]),
    ];

    public static TheoryData<int> Numbers => [.. Enumerable.Range(0, Cases.Length)];

    // on a 0 to 50 grid
    private static readonly ClipInput[] LargeHoles =
    [
        new(ClipType.Union, FillRule.NonZero,
            [[(9, 50), (38, 27), (35, 13)], [(38, 20), (27, 20), (30, 38)], [(50, 32), (34, 36), (14, 46)]], [], []),
        new(ClipType.Difference, FillRule.Negative,
            [[(7, 10), (12, 19), (11, 3)], [(5, 3), (19, 19), (17, 2)]], [],
            [[(17, 1), (15, 6), (8, 6), (19, 18)], [(1, 19), (7, 10), (21, 3)]]),
    ];

    [Theory]
    [MemberData(nameof(Numbers))]
    public void Holes_and_islands_that_an_edge_goes_through_are_kept(int number)
    {
        (ClipInput input, (long X, long Y)[] lost) = Cases[number];
        double size = Math.Abs(Geometry.Area(ClipInput.ToPaths64([lost])));

        foreach (bool isReversed in new[] { false, true })
        {
            ClipInput source = input with { ReverseSolution = isReversed };
            AssertArea(source, EngineComparison.Run(source).Closed);
            AssertArea(source, EngineComparison.RunTree(source).Closed);
            Assert.Equal(0, ResultCheck.CountMisplaced(EngineComparison.RunTree(source).Closed, isReversed));
        }

        Assert.Contains(ResultCheck.GetPaths(EngineComparison.Run(input).Closed), path => path.ToHashSet().SetEquals(lost));

        if (!CppClipper.IsAvailable) return;

        // if this fails, the original has been corrected too
        long[] original = CppClipper.Run(input).Closed;
        (double expected, double perimeter) = FaceArea.Measure(input);
        Assert.Equal(size, Math.Abs(GetArea(original) - expected), size / 50);

        // the comparison of areas finds it
        Assert.True(size > AreaComparisonTests.GetLimit(perimeter, ClipInput.ToPaths64(ResultCheck.GetPaths(original))));
        Assert.InRange(ResultCheck.Compare(input, EngineComparison.Run(input).Closed, original), 0.95, 1);
    }

    /// <summary>What lies wholly inside the triangle has its own ring, and doesn't count for or against it.</summary>
    [Theory]
    [MemberData(nameof(Numbers))]
    public void Paths_inside_the_triangle_do_not_matter(int number)
    {
        (ClipInput input, (long X, long Y)[] lost) = Cases[number];
        long x = lost.Sum(pt => pt.X) / 3, y = lost.Sum(pt => pt.Y) / 3;

        // also one that takes up most of the triangle
        (long X, long Y)[] inner = [.. lost.Select(pt => (x + ((pt.X - x) * 9 / 10), y + ((pt.Y - y) * 9 / 10)))];
        (long X, long Y)[][] paths =
        [
            inner,
            .. new long[] { 100, 1_000, 3_000 }.Select(size => new (long X, long Y)[]
                { (x - size, y - size), (x + size, y - size), (x + size, y + size), (x - size, y + size) }),
        ];

        foreach ((long X, long Y)[] shape in paths)
        {
            foreach ((long X, long Y)[] path in new[] { shape, [.. shape.Reverse()] })
            {
                ClipInput asSubject = input with { Subjects = [.. input.Subjects, path] };
                ClipInput asClip = input with { Clips = [.. input.Clips, path] };
                AssertArea(asSubject, EngineComparison.Run(asSubject).Closed);
                AssertArea(asClip, EngineComparison.Run(asClip).Closed);
            }
        }
    }

    /// <summary>The time to look at all pieces of the triangle would grow with the cube of the number of edges, so beyond a
    /// number of them it's dropped as in the original.</summary>
    [Theory]
    [InlineData(8, true)]
    [InlineData(TwistLoop.MaxCuts, false)]
    public void Edges_through_the_triangle_are_limited(int copies, bool isKept)
    {
        (ClipInput input, (long X, long Y)[] lost) = Cases[6];
        (long X, long Y)[] path = input.Subjects[0];

        // each copy goes there and back, so together they don't fill anything
        ClipInput crossed = input with
        {
            Subjects = [.. input.Subjects, .. Enumerable.Range(0, copies).SelectMany(_ => new[] { path, [.. path.Reverse()] })],
        };

        Assert.Equal(isKept, ResultCheck.GetPaths(EngineComparison.Run(crossed).Closed).Exists(p => p.ToHashSet().SetEquals(lost)));

        if (CppClipper.IsAvailable && !isKept) Assert.Equal(CppClipper.Run(crossed).Closed, EngineComparison.Run(crossed).Closed);
    }

    /// <summary>On a coarse grid the pieces are small, and some details decide that seldom matter.</summary>
    [Fact]
    public void Rare_inputs_give_the_same_points_as_the_original_or_better_ones()
    {
        Assert.SkipUnless(CppClipper.IsAvailable, CppClipper.SkipReason);

        ClipInput[] inputs =
        [
            // the triangle isn't part of a ring
            new(ClipType.Union, FillRule.Positive, [[(573, 879), (778, 161), (163, 849), (373, 613), (228, 694)]], [], []),

            // subjects and clips both go through it
            new(ClipType.Union, FillRule.EvenOdd, [[(877, 9), (535, 11), (754, 7)]], [],
                [
                    [(847, 11), (507, 11), (834, 9), (926, 9), (672, 6)], [(719, 11), (836, 10), (940, 8)],
                    [(527, 11), (342, 9), (853, 10)],
                ]),

            // the ring around it goes through it
            new(ClipType.Union, FillRule.Positive, [[(1997, 8), (1613, 16), (805, 12)]], [],
                [[(827, 13), (1875, 15), (1540, 15), (828, 13)], [(870, 13), (1727, 17), (1880, 17), (685, 13), (2349, 6)]]),
        ];

        Assert.All(inputs, input => Assert.Null(EngineComparison.FindDifference(input, () => { })));

        // as much of the triangle is right as wrong
        var tie = new ClipInput(ClipType.Union, FillRule.Negative, [[(450, 250), (349, 351), (550, 550), (149, 151)]], [], []);
        Assert.Equal(CppClipper.Run(tie).Closed, EngineComparison.Run(tie).Closed);
    }

    [Fact]
    public void Pieces_of_a_loop_add_up_to_it()
    {
        // one edge goes all the way through, and a corner of another path reaches the middle
        TwistLoop loop = MakeLoop((0, 0), (900, 0), (0, 900));
        TwistLoop.Cut[] cuts =
        [
            new(new(100, -50), new(100, 2_000), TwistLoop.CutKind.Clip),
            new(new(-50, 200), new(400, 250), TwistLoop.CutKind.Subject), new(new(400, 250), new(-50, 300), TwistLoop.CutKind.Subject),
        ];

        List<TwistLoop.Piece> pieces = loop.GetPieces([.. cuts]);

        Assert.Equal(900 * 900 / 2, pieces.Sum(piece => piece.Area), 1e-6);

        // left of the first edge, and inside the corner
        Assert.Equal(100 * (900 + 800) / 2, pieces.Where(piece => piece.ClipChange != 0).Sum(piece => piece.Area), 1e-6);
        double corner = pieces.Where(piece => piece.SubjChange != 0).Sum(piece => piece.Area);
        Assert.Equal(GetCornerArea(), corner, 1e-6);
        Assert.All(pieces, piece => Assert.Equal(0, piece.RingChange));

        // the part of the triangle -50,200 400,250 -50,300 to the right of x = 0
        static double GetCornerArea()
        {
            double height = 100 * 400 / 450.0;
            return height * 400 / 2;
        }
    }

    /// <summary>Holes as large as the triangles around them, which touch the ring around them at a corner. At some
    /// scales rounding turns the touch into a crossing. Far out such a hole is too large for doubles to measure to a
    /// fraction of a unit. With no edge through it the answer at one point inside it is enough, and with one, as in the
    /// second, the doubles only need to be precise relative to its width.</summary>
    [Theory]
    [InlineData(0, 1L, 0)]
    [InlineData(0, 1_000_000_000L, 35.37)]
    [InlineData(0, 100_000_000_000L, 0)]
    [InlineData(1, 1L, 8.4)]
    [InlineData(1, 1_000_000_000L, 8.4)]
    public void Large_holes_are_kept_at_every_scale(int number, long scale, double filledByOriginal)
    {
        ClipInput input = LargeHoles[number];
        double expected = FaceArea.Measure(RandomInput.Scale(input, 10_000)).Area / 1e8;
        ClipInput scaled = RandomInput.Scale(input, 10_000 * scale);

        Assert.Equal(expected, GetGridArea(EngineComparison.Run(scaled).Closed, 10_000 * scale), 0.01);

        // if this fails, the original has been corrected too
        if (CppClipper.IsAvailable)
            Assert.Equal(filledByOriginal, GetGridArea(CppClipper.Run(scaled).Closed, 10_000 * scale) - expected, 0.01);
    }

    /// <summary>Two spikes, each a path that goes out and back the same way, leave a hole between them. At one scale
    /// rounding splits off a loop of 1.09 there, and an edge of the hole runs along one side of it, a tenth of a unit
    /// inside. Since another ring reaches into the loop, it isn't taken for a twist and stays filled, as in the
    /// original.</summary>
    [Theory]
    [InlineData(1L, 0)]
    [InlineData(100L, 1.09)]
    [InlineData(1_000_000L, 0)]
    public void Loop_that_another_ring_reaches_into_is_kept_as_in_the_original(long scale, double filled)
    {
        var input = new ClipInput(ClipType.Union, FillRule.EvenOdd,
            [[(14, 15), (35, 7), (7, 6)], [(34, 4), (14, 23), (34, 4)]], [],
            [[(25, 12), (22, 7), (4, 25)], [(16, 24), (28, 8), (16, 24)]]);
        double expected = FaceArea.Measure(RandomInput.Scale(input, 10_000)).Area / 1e8;
        ClipInput scaled = RandomInput.Scale(input, 10_000 * scale);
        long[] result = EngineComparison.Run(scaled).Closed;

        Assert.Equal(filled, GetGridArea(result, 10_000 * scale) - expected, 0.01);

        // if this fails, the original has been corrected
        if (CppClipper.IsAvailable) Assert.Equal(CppClipper.Run(scaled).Closed, result);
    }

    private static TwistLoop MakeLoop(params (long X, long Y)[] corners)
    {
        var outrec = new OutRec(0);
        OutPt[] ops = [.. corners.Select(pt => new OutPt(new Point64(pt.X, pt.Y), outrec))];

        for (int i = 0; i < ops.Length; i++)
        {
            ops[i].Next = ops[(i + 1) % ops.Length];
            ops[(i + 1) % ops.Length].Prev = ops[i];
        }

        return new TwistLoop(ops[0]);
    }

    private static (ClipInput Input, (long X, long Y)[] Lost) Make(ClipType operation, FillRule fillRule,
        (long X, long Y)[][] subjects, (long X, long Y)[][] clips, (long X, long Y)[] lost) =>
        (RandomInput.Scale(new ClipInput(operation, fillRule, subjects, [], clips), 10_000), lost);

    private static double GetArea(long[] result) => Math.Abs(Geometry.Area(ClipInput.ToPaths64(ResultCheck.GetPaths(result))));

    // in units of the grid, added up in integers that hold the products of the largest coordinates
    private static double GetGridArea(long[] result, long scale)
    {
        Int128 twiceArea = 0;

        foreach ((long X, long Y)[] path in ResultCheck.GetPaths(result))
        {
            for (int i = 0; i < path.Length; i++)
            {
                ((long X, long Y) a, (long X, long Y) b) = (path[i], path[(i + 1) % path.Length]);
                twiceArea += ((Int128)a.X * b.Y) - ((Int128)b.X * a.Y);
            }
        }

        return Math.Abs((double)twiceArea) / 2 / scale / scale;
    }

    private static void AssertArea(ClipInput input, long[] result)
    {
        (double expected, double perimeter) = FaceArea.Measure(input);
        Assert.Equal(expected, GetArea(result), (0.71 * perimeter) + 1);
    }
}
