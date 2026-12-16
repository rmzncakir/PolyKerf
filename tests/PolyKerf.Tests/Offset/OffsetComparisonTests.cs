using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Offset;

public class OffsetComparisonTests(ITestOutputHelper output)
{
    public static bool IsAvailable => CppClipper.IsAvailable;

    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Random_offsets_give_the_same_points_as_the_original() => RandomRun.Compare(output, "POLYKERF_OFFSET_SETS",
        20_000, RandomInput.CreateOffset, OffsetComparison.FindDifference, OffsetComparison.Smaller);
}
