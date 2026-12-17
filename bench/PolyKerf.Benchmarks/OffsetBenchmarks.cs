using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using C2 = Clipper2Lib;

namespace PolyKerf.Benchmarks;

/// <summary>An offset that takes long: 1,891 points in two groups, by 2^42 units with round and bevelled joins. Made by
/// the random tests.</summary>
/// <remarks>The results differ. Around the single point of the bevelled group PolyKerf makes a square, as the C++ version
/// does, and Clipper2's C# version a circle. The groups are also wound different ways, which that version gets wrong (see
/// the README): its result has a hole that covers two thirds of the circle around the input.</remarks>
[MemoryDiagnoser]
public class OffsetBenchmarks
{
    private OffsetInput _input = null!;
    private readonly List<(JoinType Join, EndType End, Paths64 Paths)> _groups = [];
    private readonly List<(C2.JoinType Join, C2.EndType End, C2.Paths64 Paths)> _clipperGroups = [];

    [GlobalSetup]
    public void Setup()
    {
        _input = OffsetInput.Read("heavy-offset.txt");

        foreach ((string join, string end, List<(long X, long Y)[]> paths) in _input.Groups)
        {
            var ours = new Paths64();
            var theirs = new C2.Paths64();

            foreach ((long X, long Y)[] path in paths)
            {
                ours.Add(Shapes.ToPolyKerf(path));
                theirs.Add(Shapes.ToClipper2(path));
            }

            _groups.Add((Enum.Parse<JoinType>(join), Enum.Parse<EndType>(end), ours));
            _clipperGroups.Add((Enum.Parse<C2.JoinType>(join), Enum.Parse<C2.EndType>(end), theirs));
        }

        if (PolyKerf().Count == 0 || Clipper2().Count == 0) throw new InvalidOperationException("A result is empty.");
    }

    [Benchmark(Baseline = true)]
    public C2.Paths64 Clipper2()
    {
        var offset = new C2.ClipperOffset(_input.MiterLimit, _input.ArcTolerance, _input.PreserveCollinear,
            _input.ReverseSolution);

        foreach ((C2.JoinType join, C2.EndType end, C2.Paths64 paths) in _clipperGroups) offset.AddPaths(paths, join, end);

        var solution = new C2.Paths64();
        offset.Execute(_input.Delta, solution);
        return solution;
    }

    [Benchmark]
    public Paths64 PolyKerf()
    {
        var offset = new ClipperOffset(_input.MiterLimit, _input.ArcTolerance, _input.PreserveCollinear,
            _input.ReverseSolution);

        foreach ((JoinType join, EndType end, Paths64 paths) in _groups) offset.AddPaths(paths, join, end);

        var solution = new Paths64();
        offset.Execute(_input.Delta, solution);
        return solution;
    }
}
