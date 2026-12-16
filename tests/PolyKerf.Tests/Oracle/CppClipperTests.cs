using System;
using Xunit;

namespace PolyKerf.Tests.Oracle;

public class CppClipperTests
{
    public static bool IsAvailable => CppClipper.IsAvailable;

    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Reference_library_unites_two_squares()
    {
        var union = CppClipper.BooleanOp(2, 1,
            [[(0, 0), (10, 0), (10, 10), (0, 10)], [(5, 5), (15, 5), (15, 15), (5, 15)]], []);

        (long X, long Y)[] path = Assert.Single(union);
        Array.Sort(path);
        Assert.Equal([(0, 0), (0, 10), (5, 10), (5, 15), (10, 0), (10, 5), (15, 5), (15, 15)], path);
    }
}
