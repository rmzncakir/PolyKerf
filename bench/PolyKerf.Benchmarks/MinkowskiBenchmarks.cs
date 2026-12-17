using BenchmarkDotNet.Attributes;
using C2 = Clipper2Lib;

namespace PolyKerf.Benchmarks;

/// <summary>The Minkowski difference of two parts, which shows where one can't be placed without overlapping the
/// other.</summary>
[MemoryDiagnoser]
public class MinkowskiBenchmarks
{
    private Path64 _pattern = [];
    private Path64 _path = [];
    private C2.Path64 _clipperPattern = [];
    private C2.Path64 _clipperPath = [];

    /// <summary>The number of corners of each part.</summary>
    [Params(50)]
    public int Points { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        // two parts about 200 and 300 mm across, with four decimals
        (long X, long Y)[] pattern = Shapes.Gear(Points, 1_000_000, 1);
        (long X, long Y)[] path = Shapes.Gear(Points, 1_500_000, 2);
        _pattern = Shapes.ToPolyKerf(pattern);
        _path = Shapes.ToPolyKerf(path);
        _clipperPattern = Shapes.ToClipper2(pattern);
        _clipperPath = Shapes.ToClipper2(path);

        Shapes.CheckSame(PolyKerf(), Clipper2());
    }

    [Benchmark(Baseline = true)]
    public C2.Paths64 Clipper2() => C2.Clipper.MinkowskiDiff(_clipperPattern, _clipperPath, true);

    [Benchmark]
    public Paths64 PolyKerf() => Minkowski.Diff(_pattern, _path, true);
}
