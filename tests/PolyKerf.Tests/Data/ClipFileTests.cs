using System;
using System.Linq;
using Xunit;

namespace PolyKerf.Tests.Data;

public class ClipFileTests
{
    [Theory]
    [InlineData("Polygons.txt", 195)]
    [InlineData("Lines.txt", 16)]
    [InlineData("Offsets.txt", 2)]
    [InlineData("PolytreeHoleOwner.txt", 1)]
    [InlineData("PolytreeHoleOwner2.txt", 1)]
    public void Load_reads_every_case(string fileName, int expectedCases)
    {
        var cases = ClipFile.Load(fileName);

        Assert.Equal(expectedCases, cases.Count);
        Assert.All(cases, c => Assert.NotEmpty(c.Subjects.Concat(c.OpenSubjects)));
        Assert.All(cases, c => Assert.NotEqual("", c.Operation));
        Assert.All(cases, c => Assert.NotEqual("", c.FillRule));
    }

    [Fact]
    public void Load_keeps_the_values_of_a_case()
    {
        ClipCase second = ClipFile.Load("Polygons.txt")[1];

        Assert.Equal(("UNION", "EVENODD", 7900L, 2L),
            (second.Operation, second.FillRule, second.ExpectedArea, second.ExpectedCount));
        Assert.Equal([(100, 10), (150, 100), (100, 190), (50, 100)], second.Subjects[0]);
        Assert.Equal([(80, 70), (120, 80), (100, 130)], second.Subjects[1]);
    }

    [Theory]
    [InlineData("CAPTION: 1.", "SHAPE: ROUND")]
    [InlineData("CAPTION: 1.", "1,2, 3,4")]
    [InlineData("SUBJECTS", "1,2, 3,4")]
    public void Parse_rejects_what_it_does_not_know(params string[] lines) =>
        Assert.Throws<FormatException>(() => ClipFile.Parse(lines));
}
