using System;
using PolyKerf.Tests.Data;
using Xunit;

namespace PolyKerf.Tests.Oracle;

public class CppClipperTests
{
    public static bool IsAvailable => CppClipper.IsAvailable;

    // The CI sets POLYKERF_REQUIRE_ORACLE, so that a reference library that didn't build or load fails the run there
    // instead of skipping the comparisons.
    [Fact]
    public void Reference_libraries_are_there_where_required()
    {
        if (Environment.GetEnvironmentVariable("POLYKERF_REQUIRE_ORACLE") != "1") return;

        Assert.True(CppClipper.IsAvailable, CppClipper.SkipReason);
        Assert.True(CppTriangulation.IsAvailable, CppTriangulation.SkipReason);
    }

    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Reference_library_unites_two_squares()
    {
        var input = new ClipInput(ClipType.Union, FillRule.NonZero,
            [[(0, 0), (10, 0), (10, 10), (0, 10)], [(5, 5), (15, 5), (15, 15), (5, 15)]], [], []);

        (long[] closed, long[] open) = CppClipper.Run(input);

        Assert.Equal([20, 1, 8, 0, 10, 5, 15, 5, 15, 15, 5, 15, 5, 10, 0, 10, 0, 0, 10, 0], closed);
        Assert.Equal([2, 0], open);
    }
}
