using System;
using System.Collections.Generic;
using System.Linq;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Triangulation;

public class TriangulateTests
{
    private static readonly (long X, long Y)[] ReportedTangle =
    [
        (6251161, 332856160), (840876097, 97496650), (976400933, 140787098), (330832885, 702363622), (524959570, 901562500),
        (283075095, 283198665), (682169472, 407971968), (341184383, 906937707), (885255988, 51653123),
        (679161444, 348752493), (110729587, 243797389), (175478881, 936371388), (884834543, 92623405),
        (830335767, 487305557), (381715781, 603651314), (429388870, 750813644), (183632134, 133019917),
        (748295100, 710325195), (736200816, 526977435), (265700863, 815231128), (267777137, 451565516),
        (932290823, 419938943), (881163203, 459777725), (46306602, 10129599), (52939203, 969104432), (15564105, 724992816),
        (826186121, 204403883), (168323587, 84596478), (330051681, 190436576), (910281595, 436345833),
        (579089233, 926825204), (409518567, 421262563), (907897616, 740612275), (943299290, 731351779),
        (220519408, 944234682), (397472466, 978974872), (478544665, 67011261), (492508035, 881036163),
        (869736187, 774199458), (738244055, 744934646), (744662274, 427823310), (841438346, 988766232),
        (614037581, 326952247), (1868663, 40207860), (308127932, 719137146), (258010101, 520371199), (418166295, 915065961),
        (49983486, 843699463), (526874162, 817456881), (41058475, 738741192), (727641385, 611946004),
        (338496075, 630157593), (691414735, 818968108), (49426629, 734590805), (149386829, 315107107),
        (537222333, 388854339), (79101039, 347162131), (576707064, 71330961), (712674406, 422581668),
        (929289005, 867002665), (913051643, 149224610), (65254363, 479593145), (694329570, 11130378), (913734201, 50414969),
        (654447184, 797671163), (130981529, 731710403), (331099632, 659944678), (619403370, 520436929),
        (19628661, 496649629), (61993195, 185722653), (714388595, 163372694), (615296901, 93286726), (830312146, 332917500),
        (994042869, 607637909), (784366896, 187042198), (200105950, 610383617), (826144101, 905199409),
        (24835788, 324705858), (277723420, 728522750), (630447729, 937469734), (221564719, 91059621),
        (548009742, 327404397), (227909712, 840292896), (542525953, 664345792), (875391387, 975232306),
        (829573197, 125234027), (332393412, 80824462), (137298543, 537715464), (439096431, 641313184),
        (203515829, 441692082), (205715688, 667575336), (416227233, 414575851), (838344120, 95970179),
        (976010983, 268810085), (183789536, 362685970), (490023328, 406886322), (357540544, 401985157),
        (70912036, 799416867), (587931344, 340081589), (500905973, 96873619),
    ];

    private static readonly (long X, long Y)[] ReportedBand =
    [
        (148846174, -8532576), (147360289, -8327287), (145874404, -8121997), (144388521, -7916708), (142902639, -7711419),
        (141416758, -7506130), (139930879, -7300841), (138445000, -7095553), (136959121, -6890264), (135473242, -6684975),
        (133987362, -6479687), (132501482, -6274398), (131015601, -6069109), (129529718, -5863820), (128043835, -5658530),
        (126557950, -5453241), (125072064, -5247951), (123574419, -5178904), (122075337, -5126544), (120576260, -5074184),
        (119077190, -5021824), (117578126, -4969465), (116079069, -4917105), (114580016, -4864746), (113080966, -4812387),
        (111581917, -4760028), (110082866, -4707670), (108583813, -4655310), (107084755, -4602951), (105585691, -4550592),
        (104086620, -4498232), (102587542, -4445872), (101088459, -4393512), (99899974, -4352000), (99949948, -2865903),
        (99996073, -1494267), (101495224, -1544722), (102994375, -1595177), (104493526, -1645631), (105992675, -1696086),
        (107491825, -1746541), (108990974, -1796996), (110490122, -1847450), (111989270, -1897905), (113488418, -1948360),
        (114987567, -1998815), (116486715, -2049270), (117985864, -2099724), (119485014, -2150179), (120984164, -2200634),
        (122483315, -2251089), (123982466, -2301544), (125461110, -2496226), (126914912, -2865621), (128368708, -3235015),
        (129822497, -3604407), (131276276, -3973797), (132730048, -4343185), (134183812, -4712571), (135637571, -5081955),
        (137091327, -5451339), (138545083, -5820723), (139998841, -6190107), (141452605, -6559493), (142906374, -6928880),
        (144360152, -7298269), (145813939, -7667661), (147267734, -8037054), (148721535, -8406450), (149312960, -8556724),
    ];

    private static readonly (long X, long Y)[][] QuadrilateralWithHoles =
        [[(21, 67), (49, 56), (28, 0), (0, 11)], [(20, 31), (28, 12), (30, 14)], [(20, 46), (35, 39), (38, 41)]];

    public static TheoryData<string, int, Paths64> Polygons => new()
    {
        { "triangle", 1, Make([(0, 0), (10, 0), (0, 10)]) },
        { "clockwise", 2, Make([(0, 0), (0, 10), (10, 10), (10, 0)]) },
        { "with points on its edges", 6, Make([(0, 0), (5, 0), (10, 0), (10, 5), (10, 10), (5, 10), (0, 10), (0, 5)]) },
        { "with points twice", 2, Make([(0, 0), (0, 0), (10, 0), (10, 10), (10, 10), (0, 10), (0, 0)]) },
        { "with a spike", 2, Make([(0, 0), (10, 0), (10, 10), (20, 10), (10, 10), (0, 10)]) },
        { "beside a flat one", 1, Make([(0, 0), (10, 0), (0, 10)], [(20, 0), (25, 5), (30, 10)]) },
        { "under a line", 2, Make(Square(0, 10), [(-5, 5), (20, 5), (30, 5)]) },
        { "two that share an edge", 4, Make([(0, 0), (10, 0), (10, 10), (0, 10)], [(10, 0), (20, 0), (20, 10), (10, 10)]) },
        { "two that share part of an edge", 5, Make([(0, 0), (10, 0), (10, 10), (0, 10)], [(10, 5), (20, 5), (20, 10), (10, 10)]) },
        { "two that share a corner", 2, Make([(0, 0), (10, 0), (0, 10)], [(10, 0), (20, 0), (10, 10)]) },
        { "with a hole", 8, Make(Square(0, 30), Hole(10, 20)) },
        { "with holes side by side", 14, Make([(0, 0), (60, 0), (60, 30), (0, 30)], Hole(10, 20), [.. Hole(10, 20).Select(pt => (pt.X + 30, pt.Y))]) },
        { "with an island in its hole", 10, Make(Square(0, 60), Hole(10, 50), Square(20, 40)) },
        { "with a hole in an island in a hole", 16, Make(Square(0, 90), Hole(10, 80), Square(20, 70), Hole(30, 60)) },
        { "with a hole that touches an edge", 6, Make(Square(0, 30), [(15, 0), (10, 10), (20, 10)]) },
        { "with a hole that touches a corner", 5, Make(Square(0, 30), [(0, 0), (10, 20), (20, 10)]) },
        { "with a hole that touches opposite edges", 6, Make(Square(0, 30), [(15, 0), (10, 15), (15, 30), (20, 15)]) },
        { "with holes that touch each other", 12, Make(Square(0, 40), Hole(10, 20), Hole(20, 30)) },
        { "with a hole that shares an edge", 6, Make(Square(0, 30), [(10, 0), (10, 10), (20, 10), (20, 0)]) },
        { "with a hole as large as itself but for a sliver", 1, Make(Square(0, 1000), [(0, 0), (0, 1000), (999, 1000), (1000, 0)]) },
        { "one unit thin", 2, Make([(0, 0), (1_000_000_000, 1), (2_000_000_001, 2), (1_000_000_000, 0)]) },
        { "as large as possible", 8, Make(Square(-Geometry.MaxCoord, Geometry.MaxCoord), Hole(-Geometry.MaxCoord + 1, Geometry.MaxCoord - 1)) },
    };

    [Theory]
    [MemberData(nameof(Polygons))]
    public void Triangles_cover_the_polygons(string name, int count, Paths64 paths)
    {
        Assert.NotEmpty(name);
        Paths64 reversed = [.. paths.Select(path => new Path64(path.AsEnumerable().Reverse()))];

        foreach (bool useDelaunay in (bool[])[true, false])
        {
            AssertCovered(paths, useDelaunay, count);
            AssertCovered(reversed, useDelaunay, count);

            // the other way up, and the axes exchanged
            AssertCovered([.. paths.Select(path => new Path64(path.Select(pt => new Point64(pt.X, -pt.Y))))], useDelaunay, count);
            AssertCovered([.. paths.Select(path => new Path64(path.Select(pt => new Point64(pt.Y, pt.X))))], useDelaunay, count);
        }
    }

    /// <summary>The check finds everything by itself if it isn't told, or told wrongly, what cancels. That would only show in
    /// the time it takes.</summary>
    [Theory]
    [MemberData(nameof(Polygons))]
    public void Check_is_told_all_that_cancels(string name, int count, Paths64 paths)
    {
        Assert.NotEmpty(name);

        foreach (Paths64 placed in Place(paths))
        {
            var triangles = new Paths64();
            var triangulator = new Triangulator(useDelaunay: true);

            Assert.Equal(TriangulateResult.Success, triangulator.Execute(placed, triangles));
            Assert.Equal(count, triangles.Count);

            int[] pairs = triangulator.GetPairs(placed);
            Assert.True(CoverCheck.Covers(placed, triangles, pairs));

            // a side is all of another one or of an edge, or there's nothing that cancels it
            (Point64 From, Point64 To)[] sides = [.. triangles.SelectMany(GetEdges)];
            HashSet<(Point64, Point64)> others = [.. sides.Select(side => (side.To, side.From)),
                .. placed.SelectMany(GetEdges), .. placed.SelectMany(GetEdges).Select(edge => (edge.To, edge.From))];
            Assert.Equal(sides.Select(others.Contains), pairs.Take(sides.Length).Select(pair => pair >= 0));
        }

        static IEnumerable<(Point64 From, Point64 To)> GetEdges(Path64 path) =>
            path.Select((pt, i) => (pt, path[(i + 1) % path.Count]));
    }

    /// <summary>With one list for both, the triangles change the paths before they're compared with them.</summary>
    [Fact]
    public void Triangles_that_do_not_pass_the_check_are_not_returned()
    {
        Paths64 paths = Make(Square(0, 100));

        Assert.Equal(TriangulateResult.Fail, new Triangulator(useDelaunay: true).Execute(paths, paths));
        Assert.Empty(paths);
    }

    [Fact]
    public void Two_holes_in_a_quadrilateral_stay_empty()
    {
        AssertCovered(Make(QuadrilateralWithHoles), useDelaunay: true, 12);
        AssertCovered(Make(QuadrilateralWithHoles), useDelaunay: false, 12);

        Clipper.Triangulate(Make(QuadrilateralWithHoles), out Paths64 triangles);
        Assert.Equal(1746.5, Clipper.Area(triangles));
    }

    /// <summary>Clipper2 2.0 reports success here but covers more than the input.</summary>
    [Theory]
    [InlineData(true, 2559.5)]
    [InlineData(false, 2252.5)]
    public void Original_is_wrong_about_two_holes_in_a_quadrilateral(bool useDelaunay, double area)
    {
        Assert.SkipUnless(CppTriangulation.IsAvailable, CppTriangulation.SkipReason);

        (int result, long[] packed) = CppTriangulation.Run(QuadrilateralWithHoles, useDelaunay);

        // after the length and the number of triangles, each has its number of points, a zero, and the points
        IEnumerable<Path64> triangles = packed.Skip(2).Chunk(8)
            .Select(t => new Path64 { new(t[2], t[3]), new(t[4], t[5]), new(t[6], t[7]) });
        Assert.Equal((int)TriangulateResult.Success, result);
        Assert.Equal(area, triangles.Sum(triangle => Math.Abs(Clipper.Area(triangle))));
    }

    [Theory] // AngusJohnson/Clipper2#1058, which never ended
    [InlineData(true)]
    [InlineData(false)]
    public void Union_of_a_tangle_can_be_triangulated(bool useDelaunay)
    {
        Paths64 union = Clipper.Union(Make(ReportedTangle), FillRule.NonZero);
        var triangles = new Paths64();
        var triangulator = new Triangulator(useDelaunay);

        Assert.Equal(TriangulateResult.Success, triangulator.Execute(union, triangles));
        Assert.Null(TriangleCover.FindErrorBeyond(union, triangles, 2.01, new Random(1)));
        Assert.InRange(Math.Abs(Clipper.Area(triangles) / Clipper.Area(union) - 1), 0, 1e-9);
    }

    [Theory] // a comment on AngusJohnson/Clipper2#1058, which never ended either
    [InlineData(0)]
    [InlineData(3)]
    public void Polygons_with_decimals_are_rounded_first(int decimalPlaces)
    {
        PathsD paths =
        [
            [
                new(352.07, -1.02), new(330.13, 21), new(471, 21), new(471, 321), new(237.91, 321), new(198.45, 389.35),
                new(-61.35, 239.35), new(22.5, 94.11), new(-72.19, -0.22), new(139.53, -212.76),
            ],
            [
                new(33.868, -0.424), new(117.303, 82.696), new(116.096, 82), new(41.096, 211.904), new(171, 286.904),
                new(246, 157), new(146.183, 99.37), new(246, -0.824), new(139.734, -106.69),
            ],
            [new(246, 96), new(246, 246), new(396, 246), new(396, 96)],
        ];

        Assert.Equal(TriangulateResult.Success, Clipper.Triangulate(paths, decimalPlaces, out PathsD triangles));
        Assert.All(triangles, triangle => Assert.Equal(3, triangle.Count));
        Assert.InRange(Clipper.Area(triangles) / Math.Abs(Clipper.Area(paths)), 0.99, 1.01);
        Assert.All(triangles.SelectMany(triangle => triangle), pt =>
            Assert.Contains(paths.SelectMany(path => path), other =>
                Math.Abs(pt.x - other.x) <= Math.Pow(10, -decimalPlaces) && Math.Abs(pt.y - other.y) <= Math.Pow(10, -decimalPlaces)));
    }

    [Fact] // AngusJohnson/Clipper2#1075, which failed
    public void Band_with_a_point_on_an_edge_can_be_triangulated()
    {
        AssertCovered(Make(ReportedBand), useDelaunay: true, ReportedBand.Length - 2);
        AssertCovered(Make(ReportedBand), useDelaunay: false, ReportedBand.Length - 2);
    }

    /// <summary>The second edge crosses the first one as far as given.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(100, false)]
    public void Edges_may_cross_by_two_units(int depth, bool isFine)
    {
        AssertRepaired(Make([(20_000, 70_000), (30_000, 70_000), (30_000, 75_000), (20_000, 75_000)],
            [(22_000, 65_000), (28_000, 65_000), (25_000, 70_000 + depth)]), isFine);
    }

    /// <summary>The same with an edge that rises by 3 for each 4 it goes right. The tip of the other polygon is beyond its
    /// middle, by 1.4, 2 and 2.2 units.</summary>
    [Theory]
    [InlineData(-1, 1, true)]
    [InlineData(-2, 1, true)]
    [InlineData(-1, 2, false)]
    public void Slanted_edges_may_cross_by_two_units(int x, int y, bool isFine)
    {
        AssertRepaired(Make([(0, 0), (8_000, 6_000), (5_000, 10_000), (-3_000, 4_000)],
            [(4_600, -2_800), (9_400, 800), (4_000 + x, 3_000 + y)]), isFine);
    }

    /// <summary>A strip of the given width lies on the edge of a square, once more or the wrong way.</summary>
    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Thin_overlap_is_covered_once_and_thin_wrong_way_left_out(int width, bool isFine)
    {
        Path64 square = [new(0, 0), new(1_000, 0), new(1_000, 1_000), new(0, 1_000)];
        Path64 strip = [new(0, -width), new(1_000, -width), new(1_000, 0), new(0, 0)];
        Path64 inside = [new(0, 0), new(1_000, 0), new(1_000, width), new(0, width)];

        foreach ((Paths64 paths, double area) in new (Paths64, double)[]
        {
            ([square, strip, strip], 1_000.0 * (1_000 + width)),
            ([square, inside], 1_000.0 * 1_000),
            ([square, [.. Enumerable.Reverse(strip)]], 1_000.0 * 1_000),
        })
        {
            foreach (Paths64 placed in Place(paths))
            {
                TriangulateResult result = Clipper.Triangulate(placed, out Paths64 triangles);

                Assert.Equal(isFine ? TriangulateResult.Success : TriangulateResult.PathsIntersect, result);
                Assert.Equal(isFine ? area : 0, Clipper.Area(triangles));
            }
        }
    }

    public static TheoryData<string, bool, Paths64> Overlaps => new()
    {
        { "2.8 wide and slanted", true, Make([(0, 0), (1_000, 1_000), (998, 1_002), (-2, 2)]) },
        { "4.2 wide and slanted", false, Make([(0, 0), (1_000, 1_000), (997, 1_003), (-3, 3)]) },
        { "3 wide and short", true, Make(Square(0, 3)) },
        { "6 wide and short", false, Make(Square(0, 6)) },
        { "a triangle 3 high", true, Make([(0, 0), (1_000, 0), (300, 3)]) },
        { "a triangle 9 high", false, Make([(0, 0), (1_000, 0), (300, 9)]) },
        { "3 wide with many points", true, Make(Band(3)) },
        { "6 wide with many points", false, Make(Band(6)) },
        { "4 wide with a corner of each in the middle", true, Make([(0, 0), (4, 0), (2, 2)], [(4, 0), (4, 4), (2, 2)],
            [(4, 4), (0, 4), (2, 2)], [(0, 4), (0, 0), (2, 2)]) },
    };

    /// <summary>What's covered twice has to be thin, wherever its points are and whichever way it lies.</summary>
    [Theory]
    [MemberData(nameof(Overlaps))]
    public void Overlap_is_covered_once_only_if_it_is_thin(string name, bool isFine, Paths64 paths)
    {
        Assert.NotEmpty(name);
        double area = Clipper.Area(paths) + 1_000_000;

        foreach (Paths64 placed in Place([.. paths, .. paths, .. Make(Square(2_000, 3_000))]))
        {
            TriangulateResult result = Clipper.Triangulate(placed, out Paths64 triangles);

            Assert.Equal(isFine ? TriangulateResult.Success : TriangulateResult.PathsIntersect, result);
            Assert.Equal(isFine ? area : 0, Clipper.Area(triangles));
        }
    }

    /// <summary>Their areas add up to nothing, which counts as positive.</summary>
    [Fact]
    public void Of_two_opposite_slivers_the_one_that_turns_left_is_covered()
    {
        Path64 left = [new(0, 0), new(1_000, 0), new(300, 3)], right = [new(0, 100), new(300, 103), new(1_000, 100)];

        foreach (Paths64 paths in Place([left, right]))
        {
            Assert.Equal(TriangulateResult.Success, Clipper.Triangulate(paths, out Paths64 triangles));
            Assert.Equal(paths.Find(path => Clipper.Area(path) > 0)!.ToHashSet(), Assert.Single(triangles).ToHashSet());
        }
    }

    // with a point every two units on both long sides
    private static (long X, long Y)[] Band(int width) =>
        [.. Enumerable.Range(0, 40).Select(i => (2L * i, 0L)), .. Enumerable.Range(0, 40).Select(i => (78L - (2 * i), (long)width))];

    /// <summary>A thin triangle wound the wrong way is left out, while a path with no inside runs through its middle. From
    /// a random input.</summary>
    [Fact]
    public void Sliver_with_a_flat_path_through_it_is_left_out()
    {
        Paths64 paths = Make([(4, 6), (0, 6), (0, 5), (5, 1), (4, 4), (4, 5)], [(7, 1), (7, 5), (7, 5)], [(8, 3), (8, 2), (5, 2)]);

        Assert.Equal(TriangulateResult.Success, Clipper.Triangulate(paths, out Paths64 triangles));
        Assert.Equal(Clipper.Area(paths[0]), Clipper.Area(triangles));
    }

    /// <summary>Repairs don't add up: each is measured from where the edge was in the beginning.</summary>
    [Fact]
    public void Points_can_not_drag_an_edge_away()
    {
        // the tips go up one unit at a time from both ends, so each would be near an edge that already goes to the one before
        Path64[] spikes = [.. Enumerable.Range(1, 19).Select(i => new Path64
            { new((i * 1_000) - 400, -5_000), new((i * 1_000) + 400, -5_000), new(i * 1_000, Math.Min(i, 20 - i)) })];
        Path64 square = Make([(0, 0), (20_000, 0), (20_000, 5_000), (0, 5_000)])[0];

        // the order of the input decides when that edge gets its turn
        for (int i = 0; i < 4 * spikes.Length; i++)
        {
            Path64 turned = [.. square.Skip(i % 4), .. square.Take(i % 4)];
            Paths64 paths = [.. spikes.Take(i / 4), turned, .. spikes.Skip(i / 4)];

            Assert.Equal(TriangulateResult.PathsIntersect, Clipper.Triangulate(paths, out Paths64 triangles));
            Assert.Empty(triangles);
        }
    }

    public static TheoryData<string, Paths64> Refused => new()
    {
        { "bow tie", Make([(0, 0), (100, 100), (100, 0), (0, 100)]) },
        { "crossing", Make(Square(0, 100), Square(50, 150)) },
        { "one in the other, the same way", Make(Square(0, 100), Square(25, 75)) },
        { "twice the same", Make(Square(0, 100), Square(0, 100)) },
        { "a hole outside", Make(Square(0, 100), Hole(200, 250)) },
        { "two opposite ones of the same size", Make(Square(0, 100), Hole(200, 300)) },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void Polygons_that_cross_or_overlap_are_refused(string name, Paths64 paths)
    {
        Assert.NotEmpty(name);

        foreach (Paths64 placed in Place(paths))
        {
            Assert.Equal(TriangulateResult.PathsIntersect, Clipper.Triangulate(placed, out Paths64 triangles));
            Assert.Empty(triangles);
        }
    }

    public static TheoryData<string, Paths64> Empty => new()
    {
        { "nothing", [] },
        { "empty paths", [[], []] },
        { "a point", Make([(1, 1)]) },
        { "a point many times", Make([(1, 1), (1, 1), (1, 1), (1, 1)]) },
        { "a line", Make([(0, 0), (10, 10)]) },
        { "a line with points", Make([(0, 0), (10, 10), (5, 5), (20, 20)]) },
        { "lines that cross", Make([(0, 0), (10, 10), (4, 4)], [(0, 10), (10, 0), (3, 7)]) },
        { "a polygon and a hole of the same shape", Make(Square(0, 100), Hole(0, 100)) },
    };

    [Theory]
    [MemberData(nameof(Empty))]
    public void Without_an_inside_there_are_no_polygons(string name, Paths64 paths)
    {
        Assert.NotEmpty(name);
        Assert.Equal(TriangulateResult.NoPolygons, Clipper.Triangulate(paths, out Paths64 triangles));
        Assert.Empty(triangles);
    }

    [Fact]
    public void Bad_arguments_throw()
    {
        Assert.Throws<ArgumentNullException>(() => Clipper.Triangulate(null!, out _));
        Assert.Throws<ArgumentNullException>(() => Clipper.Triangulate(null!, 2, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.Triangulate(Make([(0, 0), (long.MaxValue, 0), (0, 5)]), out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.Triangulate([[new(0, 0), new(double.NaN, 0), new(0, 5)]], 2, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => Clipper.Triangulate([[new(0, 0), new(5, 0), new(0, 5)]], 9, out _));
    }

    [Fact]
    public void Input_stays_as_it_was_and_the_result_is_always_the_same()
    {
        Paths64 paths = Data.PartShapes.Create(3), copy = [.. paths.Select(path => new Path64(path))];

        Clipper.Triangulate(paths, out Paths64 first);
        Clipper.Triangulate(paths, out Paths64 second);

        Assert.Equal(copy.SelectMany(path => path), paths.SelectMany(path => path));
        Assert.Equal(first.SelectMany(path => path), second.SelectMany(path => path));
    }

    [Fact]
    public void Delaunay_triangles_are_used_wherever_the_edges_allow_it()
    {
        for (int i = 0; i < 500; i++)
        {
            Paths64 paths = Data.PartShapes.Create(i);

            Clipper.Triangulate(paths, out Paths64 triangles);

            AssertDelaunay(paths, triangles);
        }
    }

    /// <summary>Without corners of neighbours in the triangles' circles there are no needlessly thin ones.</summary>
    [Fact]
    public void Delaunay_triangles_avoid_sharp_corners()
    {
        // a point above the middle of a long edge, so that the other diagonal is far better
        Paths64 paths = Make([(0, 0), (50, -10), (100, 0), (50, 10)]);

        Clipper.Triangulate(paths, out Paths64 triangles);

        Assert.Equal(2, triangles.Count);
        Assert.All(triangles, triangle => Assert.True(triangle.Contains(new Point64(50, 10)) && triangle.Contains(new Point64(50, -10))));
    }

    /// <summary>The edges are put in by steps through the order they come in, which spreads them out. Given in the order
    /// that undoes this, the strips come one after the other, and each crosses what was filled in beside the last. That
    /// takes steps in proportion to the square of the points, beyond a limit in proportion to the points that there used
    /// to be.</summary>
    [Fact]
    public void Edges_in_the_worst_order_still_succeed()
    {
        const int strips = 8_000, count = 4 * strips;
        int step = (int)(count * 0.6180339887498949), at = 0;

        while (Gcd(step, count) != 1) step++;

        // the strip whose edges come first is put in first
        var turn = new int[strips];

        for (int k = 0; k < count; k++, at = (at + step) % count)
        {
            if (at % 4 == 0) turn[at / 4] = k;
        }

        int[] rank = new int[strips], byTurn = [.. Enumerable.Range(0, strips).OrderBy(i => turn[i])];

        for (int r = 0; r < strips; r++) rank[byTurn[r]] = r;

        Paths64 paths = [.. Enumerable.Range(0, strips).Select(i => new Path64
            { new(200L * rank[i], 0), new((200L * rank[i]) + 100, 0), new((200L * rank[i]) + 10_000_100, 10_000_000), new((200L * rank[i]) + 10_000_000, 10_000_000) })];
        var triangles = new Paths64();
        var triangulator = new Triangulator(useDelaunay: false);

        Assert.Equal(TriangulateResult.Success, triangulator.Execute(paths, triangles));
        Assert.Equal(2 * strips, triangles.Count);
        Assert.Equal(1e7 * 100 * strips, Clipper.Area(triangles));
        Assert.InRange((double)triangulator.Steps / count, 1_000, double.MaxValue);

        static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
    }

    /// <summary>With nothing in the way, finding each edge is all there is to count.</summary>
    [Fact]
    public void Finding_an_edge_counts_as_a_step()
    {
        var triangulator = new Triangulator(useDelaunay: true);

        Assert.Equal(TriangulateResult.Success, triangulator.Execute(Make([(0, 0), (10, 0), (0, 10)]), []));
        Assert.InRange(triangulator.Steps, 3, 12);
    }

    /// <summary>Shapes on which simple ways to connect the points, or to put in the edges, take a number of steps that grows
    /// with the square of the number of points.</summary>
    [Theory]
    [InlineData("comb")]
    [InlineData("turned comb")]
    [InlineData("slanted strips")]
    [InlineData("pie")]
    [InlineData("flat rings")]
    [InlineData("star")]
    [InlineData("zigzag")]
    [InlineData("points on the edges of a square")]
    public void Steps_stay_in_proportion_to_the_points(string shape)
    {
        const int size = 5_000;
        Paths64 paths = shape switch
        {
            "comb" => [Comb(size)],
            "turned comb" => [[.. Comb(size).Select(pt => new Point64(-pt.Y, pt.X))]],
            "slanted strips" => [.. Enumerable.Range(0, size).Select(i => new Path64
                { new(200 * i, 0), new((200 * i) + 100, 0), new((200 * i) + 10_000_100, 10_000_000), new((200 * i) + 10_000_000, 10_000_000) })],
            "pie" => [.. Enumerable.Range(0, size).Select(i => new Path64 { new(0, 0), OnCircle(2 * i, 2 * size), OnCircle((2 * i) + 1, 2 * size) })],
            "flat rings" => [.. Enumerable.Range(1, size).Select(i => i % 2 == 0 ? Flat(i) : new Path64(Flat(i).AsEnumerable().Reverse()))],
            "star" => [[.. Enumerable.Range(0, 4 * size).Select(i => OnCircle(i, 4 * size, 0.3 + (0.7 * (i * 7919 % 1000) / 1000)))]],
            "zigzag" => [[.. Enumerable.Range(0, 2 * size).Select(Zig), .. Enumerable.Range(1, 2 * size).Select(i => Zig((2 * size) - i) + new Point64(-1_000_000, 0))]],
            _ => [[.. Enumerable.Range(0, 4 * size).Select(i => (i / size) switch
                { 0 => new Point64(i, 0), 1 => new(size, i - size), 2 => new((3 * size) - i, size), _ => new(0, (4 * size) - i) })]],
        };
        var triangles = new Paths64();
        var triangulator = new Triangulator(useDelaunay: true);

        Assert.Equal(TriangulateResult.Success, triangulator.Execute(paths, triangles));
        Assert.Null(TriangleCover.FindError(paths, triangles));

        // for these two the limit on swaps leaves some thin triangles
        bool isLimited = shape is "flat rings" or "points on the edges of a square";
        Assert.InRange((double)triangulator.Steps / paths.Sum(path => path.Count), 0, isLimited ? 150 : 60);

        if (!isLimited) AssertDelaunay(paths, triangles);

        static Path64 Comb(int teeth)
        {
            Path64 path = [new(0, -5), new(10 * teeth, -5)];

            for (int i = teeth - 1; i >= 0; i--)
                path.AddRange([new((10 * i) + 9, 0), new((10 * i) + 8, 5_000), new((10 * i) + 5, 5_000), new((10 * i) + 4, 0)]);

            return path;
        }

        static Point64 Zig(int i) => new(i % 2 * -1_000_000, 10 * i);

        static Path64 Flat(long i) => [new(-100 * i, -101 * i), new(100 * i, 99 * i), new(100 * i, 101 * i), new(-100 * i, -99 * i)];

        static Point64 OnCircle(int i, int count, double radius = 1)
        {
            (double sin, double cos) = Math.SinCos(2 * Math.PI * i / count);
            return new Point64(Math.Round(1e8 * radius * cos), Math.Round(1e8 * radius * sin));
        }
    }

    /// <summary>Here the proof that an overlap is thin enough takes a number of steps that grows with the square of the number
    /// of points. It gives up instead.</summary>
    [Fact]
    public void Checking_thin_overlaps_does_not_take_forever()
    {
        // a band that's one unit wide, with many points on one side only, twice
        Path64 band = [new(0, 0), new(1_000_000, 0), .. Enumerable.Range(0, 20_000).Select(i => new Point64(1_000_000 - (50 * i), 1 + (i % 2)))];
        var triangles = new Paths64();
        var triangulator = new Triangulator(useDelaunay: false);

        TriangulateResult result = triangulator.Execute([band, [.. band], Make(Square(-10, -5))[0]], triangles);

        Assert.Equal(TriangulateResult.PathsIntersect, result);
        Assert.Empty(triangles);
    }

    // no corner of a neighbour may be in a triangle's circle, unless the edge between them belongs to the polygons
    private static void AssertDelaunay(Paths64 paths, Paths64 triangles)
    {
        HashSet<(Point64, Point64)> edges = [.. paths.SelectMany(path =>
            path.SelectMany((pt, i) => new[] { (pt, path[(i + 1) % path.Count]), (path[(i + 1) % path.Count], pt) }))];
        var apexes = new Dictionary<(Point64, Point64), Point64>();

        foreach (Path64 t in triangles)
        {
            for (int i = 0; i < 3; i++) apexes[(t[i], t[(i + 1) % 3])] = t[(i + 2) % 3];
        }

        foreach (((Point64 a, Point64 b), Point64 c) in apexes)
        {
            if (edges.Contains((a, b)) || !apexes.TryGetValue((b, a), out Point64 d)) continue;

            double ax = a.X - d.X, ay = a.Y - d.Y, bx = b.X - d.X, by = b.Y - d.Y, cx = c.X - d.X, cy = c.Y - d.Y;
            double a2 = (ax * ax) + (ay * ay), b2 = (bx * bx) + (by * by), c2 = (cx * cx) + (cy * cy);
            double inside = (a2 * ((bx * cy) - (cx * by))) + (b2 * ((cx * ay) - (ax * cy))) + (c2 * ((ax * by) - (bx * ay)));
            Assert.True(inside <= 1e-12 * a2 * Math.Max(b2, c2) * 4, $"the edge from {a} to {b} should go from {c} to {d}");
        }
    }

    private static void AssertRepaired(Paths64 paths, bool isFine)
    {
        foreach (Paths64 placed in Place(paths))
        {
            var triangles = new Paths64();
            var triangulator = new Triangulator(useDelaunay: true);

            Assert.Equal(isFine ? TriangulateResult.Success : TriangulateResult.PathsIntersect, triangulator.Execute(placed, triangles));
            Assert.Equal(isFine ? 1 : 0, triangulator.Repairs);
            Assert.Equal(isFine, triangles.Count > 0);

            if (isFine) Assert.Null(TriangleCover.FindErrorBeyond(placed, triangles, 2.01, new Random(1)));
        }
    }

    private static void AssertCovered(Paths64 paths, bool useDelaunay, int count)
    {
        Assert.Equal(TriangulateResult.Success, Clipper.Triangulate(paths, out Paths64 triangles, useDelaunay));
        Assert.Null(TriangleCover.FindError(paths, triangles));
        Assert.Equal(count, triangles.Count);
    }

    // turned by each quarter, and the mirror images of these
    private static IEnumerable<Paths64> Place(Paths64 paths)
    {
        Func<Point64, Point64>[] places =
        [
            pt => pt, pt => new(-pt.Y, pt.X), pt => new(-pt.X, -pt.Y), pt => new(pt.Y, -pt.X),
            pt => new(pt.X, -pt.Y), pt => new(pt.Y, pt.X), pt => new(-pt.X, pt.Y), pt => new(-pt.Y, -pt.X),
        ];

        return places.Select(place => new Paths64(paths.Select(path => new Path64(path.Select(place)))));
    }

    private static (long X, long Y)[] Square(long from, long to) => [(from, from), (to, from), (to, to), (from, to)];

    private static (long X, long Y)[] Hole(long from, long to) => [(from, from), (from, to), (to, to), (to, from)];

    private static Paths64 Make(params IEnumerable<(long X, long Y)[]> paths) => Data.ClipInput.ToPaths64(paths);
}
