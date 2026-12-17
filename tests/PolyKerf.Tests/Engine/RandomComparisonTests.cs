using System.Threading;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

public class RandomComparisonTests(ITestOutputHelper output)
{
    public static bool IsAvailable => CppClipper.IsAvailable;

    /// <summary>Each input is compared as paths and as a tree.</summary>
    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Random_input_gives_the_same_points_as_the_original_or_better_ones()
    {
        int corrected = 0;

        RandomRun.Compare(output, "POLYKERF_RANDOM_SETS", 50_000, RandomInput.Create,
            input => EngineComparison.FindDifference(input, () => Interlocked.Increment(ref corrected)), EngineComparison.Smaller);

        output.WriteLine($"{corrected} of them differ because PolyKerf corrects the original.");
        Assert.NotEqual(0, corrected);
    }
}
