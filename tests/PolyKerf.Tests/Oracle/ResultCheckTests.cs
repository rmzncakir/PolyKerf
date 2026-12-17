using System.Collections.Generic;
using System.Linq;
using PolyKerf.Tests.Data;
using Xunit;

namespace PolyKerf.Tests.Oracle;

public class ResultCheckTests
{
    private static readonly (long X, long Y)[] Square = [(0, 0), (10, 0), (10, 10), (0, 10)];

    /// <summary>Only the triangle where the results differ counts, not the square that both have right.</summary>
    [Fact]
    public void Only_where_the_results_differ_counts()
    {
        var input = new ClipInput(ClipType.Union, FillRule.NonZero, [Square], [], []);
        (long X, long Y)[] notched = [(0, 0), (5, -1), (10, 0), (10, 10), (0, 10)];

        Assert.Equal(1, ResultCheck.Compare(input, Pack(Square), Pack(notched)));
        Assert.Equal(-1, ResultCheck.Compare(input, Pack(notched), Pack(Square)));
        Assert.Equal(0, ResultCheck.Compare(input, Pack(Square), Pack([(10, 0), (10, 10), (0, 10), (0, 0)])));
    }

    [Fact]
    public void Slivers_are_not_counted_as_misplaced()
    {
        (long X, long Y)[] hole = [.. Square.Select(pt => (pt.X + 20, pt.Y)).Reverse()];
        (long X, long Y)[] sliver = [(40, 0), (140, 1), (140, 0)];
        (long X, long Y)[] spike = [(0, 20), (100, 20), (50, 20)];

        Assert.Equal(1, ResultCheck.CountMisplaced(Pack(Square, hole, sliver, spike), isReversed: false));
        Assert.Equal(2, ResultCheck.CountMisplaced(Pack(Square, hole, [(40, 0), (140, 30), (140, 0)]), isReversed: false));
    }

    // paths without children, in the form of CppClipper.Run
    private static long[] Pack(params (long X, long Y)[][] paths)
    {
        var result = new List<long> { 0, paths.Length };

        foreach ((long X, long Y)[] path in paths)
        {
            result.Add(path.Length);
            result.Add(0);
            result.AddRange(path.SelectMany(pt => new[] { pt.X, pt.Y }));
        }

        result[0] = result.Count;
        return [.. result];
    }
}
