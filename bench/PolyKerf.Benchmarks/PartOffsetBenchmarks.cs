using System;
using BenchmarkDotNet.Attributes;
using C2 = Clipper2Lib;

namespace PolyKerf.Benchmarks;

/// <summary>A part with teeth and four round holes, 264 points in all, grown by a kerf with round joins.</summary>
[MemoryDiagnoser]
public class PartOffsetBenchmarks
{
    private Paths64 _part = [];
    private C2.Paths64 _clipperPart = [];

    /// <summary>How far the part grows: 0.2 mm, with four decimals.</summary>
    private const double Delta = 2_000;

    [GlobalSetup]
    public void Setup()
    {
        _part = Shapes.ToPolyKerf(Shapes.Part(1_000_000));
        _clipperPart = Shapes.ToClipper2(Shapes.Part(1_000_000));

        Paths64 result = PolyKerf();
        double ours = Clipper.Area(result), theirs = C2.Clipper.Area(Clipper2());

        if (Math.Abs(ours - theirs) > Shapes.GetLength(result))
            throw new InvalidOperationException($"The areas differ: {ours} and {theirs}.");
    }

    [Benchmark(Baseline = true)]
    public C2.Paths64 Clipper2() => C2.Clipper.InflatePaths(_clipperPart, Delta, C2.JoinType.Round, C2.EndType.Polygon);

    [Benchmark]
    public Paths64 PolyKerf() => Clipper.InflatePaths(_part, Delta, JoinType.Round, EndType.Polygon);
}
