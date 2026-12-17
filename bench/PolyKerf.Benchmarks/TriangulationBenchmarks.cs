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
        double area = Clipper.Area(_part);

        if (Clipper.Triangulate(_part, out Paths64 ours) != TriangulateResult.Success ||
            Math.Abs(Math.Abs(Clipper.Area(ours)) - area) > 1e-9 * area)
            throw new InvalidOperationException("PolyKerf doesn't cover the part.");

        if (C2.Clipper.Triangulate(_clipperPart, out C2.Paths64 theirs) != C2.TriangulateResult.success ||
            Math.Abs(Math.Abs(C2.Clipper.Area(theirs)) - area) > 1e-9 * area)
            throw new InvalidOperationException("Clipper2 doesn't cover the part.");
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
