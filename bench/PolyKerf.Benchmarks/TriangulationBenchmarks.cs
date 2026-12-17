using System;
using BenchmarkDotNet.Attributes;
using C2 = Clipper2Lib;

namespace PolyKerf.Benchmarks;

/// <summary>A part with teeth and four round holes, 264 points in all.</summary>
[MemoryDiagnoser]
public class TriangulationBenchmarks
{
    private Paths64 _part = [];
    private C2.Paths64 _clipperPart = [];

    [GlobalSetup]
    public void Setup()
    {
        // about 200 mm across, with four decimals
        _part = Shapes.ToPolyKerf(Shapes.Part(1_000_000));
        _clipperPart = Shapes.ToClipper2(Shapes.Part(1_000_000));
        if (Clipper.Triangulate(_part, out Paths64 ours) != TriangulateResult.Success ||
            C2.Clipper.Triangulate(_clipperPart, out C2.Paths64 theirs) != C2.TriangulateResult.success)
            throw new InvalidOperationException("A triangulation failed.");

        Shapes.CheckCover(ours, _part, "PolyKerf");
        Shapes.CheckCover(Shapes.FromClipper2(theirs), _part, "Clipper2");
    }

    [Benchmark(Baseline = true)]
    public C2.Paths64 Clipper2()
    {
        C2.Clipper.Triangulate(_clipperPart, out C2.Paths64 solution);
        return solution;
    }

    [Benchmark]
    public Paths64 PolyKerf()
    {
        Clipper.Triangulate(_part, out Paths64 solution);
        return solution;
    }
}
