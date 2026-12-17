using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

public class UpstreamCaseTests(ITestOutputHelper output)
{
    public static bool IsAvailable => CppClipper.IsAvailable;

    /// <summary>The expected areas and counts come with the files, and the tolerances from the original tests.</summary>
    [Fact]
    public void Polygon_cases_have_the_expected_area_and_count()
    {
        foreach (ClipCase test in ClipFile.Load("Polygons.txt"))
        {
            ClipInput input = ToInput(test);
            var closed = new Paths64();
            var tree = new PolyTree64();
            Assert.True(Execute(input, (c, o) => c.Execute(input.Operation, input.FillRule, closed, o)));
            Assert.True(Execute(input, (c, o) => c.Execute(input.Operation, input.FillRule, tree, o)));

            double area = Geometry.Area(closed);
            (double treeArea, int treeCount) = Measure(tree);

            if (test.ExpectedCount > 0)
                Assert.InRange(Math.Abs(closed.Count - test.ExpectedCount), 0, CountTolerance(test.Number));

            if (test.ExpectedArea > 0)
                Assert.InRange(Math.Abs(area - test.ExpectedArea), 0, AreaTolerance(test.Number) * area);

            Assert.Equal(closed.Count, treeCount);
            Assert.Equal(area, treeArea, Math.Abs(area) * 1e-9);
        }
    }

    [Theory]
    [InlineData("Polygons.txt")]
    [InlineData("Lines.txt")]
    [InlineData("CppTests.txt")]
    [InlineData("PolytreeHoleOwner.txt")]
    [InlineData("PolytreeHoleOwner2.txt")]
    public void Every_case_gives_the_same_points_as_the_original_or_better_ones(string fileName)
    {
        Assert.SkipUnless(CppClipper.IsAvailable, CppClipper.SkipReason);
        int compared = 0, outOfRange = 0, corrected = 0;

        foreach (ClipCase test in ClipFile.Load(fileName))
        {
            ClipInput source = ToInput(test);

            if (!IsInRange(source))
            {
                outOfRange++;
                continue;
            }

            foreach (ClipType operation in (ClipType[])[ClipType.Intersection, ClipType.Union, ClipType.Difference, ClipType.Xor])
            foreach (FillRule fillRule in Enum.GetValues<FillRule>())
            foreach (bool collinear in (bool[])[true, false])
            {
                ClipInput input = source with { Operation = operation, FillRule = fillRule, PreserveCollinear = collinear };
                string? difference = EngineComparison.FindDifference(input, () => corrected++);
                Assert.True(difference is null, $"{fileName} {test.Number}, {operation} {fillRule}: {difference}");
                compared++;
            }
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{fileName}: {compared} inputs compared with C++, {corrected} corrected, {outOfRange} cases out of range."));
        Assert.NotEqual(0, compared);
    }

    [Fact]
    public void Indexed_and_plain_nesting_give_the_same_tree()
    {
        foreach (string fileName in new[] { "Polygons.txt", "CppTests.txt", "PolytreeHoleOwner.txt", "PolytreeHoleOwner2.txt" })
        foreach (ClipInput input in ClipFile.Load(fileName).Select(ToInput).Where(IsInRange))
        {
            Assert.Equal(EngineComparison.RunTree(input, int.MaxValue).Closed, EngineComparison.RunTree(input, 0).Closed);
        }
    }

    private static ClipInput ToInput(ClipCase test) => new(
        test.Operation switch
        {
            "INTERSECTION" => ClipType.Intersection,
            "UNION" => ClipType.Union,
            "DIFFERENCE" => ClipType.Difference,
            _ => throw new InvalidOperationException(test.Operation),
        },
        Enum.Parse<FillRule>(test.FillRule, ignoreCase: true), test.Subjects, test.OpenSubjects, test.Clips);

    private static bool IsInRange(ClipInput input) => input.Subjects.Concat(input.OpenSubjects).Concat(input.Clips)
        .SelectMany(p => p)
        .All(pt => Math.Abs((double)pt.X) <= Geometry.MaxCoord && Math.Abs((double)pt.Y) <= Geometry.MaxCoord);

    private static bool Execute(ClipInput input, Func<Clipper64, Paths64, bool> run)
    {
        var clipper = new Clipper64();
        clipper.AddSubject(ClipInput.ToPaths64(input.Subjects));
        clipper.AddOpenSubject(ClipInput.ToPaths64(input.OpenSubjects));
        clipper.AddClip(ClipInput.ToPaths64(input.Clips));
        return run(clipper, []);
    }

    private static (double Area, int Count) Measure(PolyPath node)
    {
        double area = 0;
        int count = 0;

        foreach (PolyPath child in node)
        {
            (double childArea, int childCount) = Measure(child);
            area += Geometry.Area(((PolyTree64)child).Polygon) + childArea;
            count += 1 + childCount;
        }

        return (area, count);
    }

    private static int CountTolerance(int number) => number switch
    {
        120 or 121 or 130 or 138 or 140 or 148 or 163 or 165 or 166 or 167 or 168 or 172 or 173 or 175 or 178 or 180 => 5,
        126 => 3,
        16 or 27 or 181 or (>= 120 and <= 184) => 2,
        23 or 45 or 87 or 102 or 111 or 113 or 191 => 1,
        _ => 0,
    };

    private static double AreaTolerance(int number) => number switch
    {
        19 or 22 or 23 or 24 => 0.5,
        193 => 0.2,
        63 => 0.1,
        16 => 0.075,
        26 => 0.05,
        15 or 52 or 53 or 54 or 59 or 60 or 64 or 66 or 117 or 119 or 184 => 0.02,
        _ => 0.01,
    };
}
