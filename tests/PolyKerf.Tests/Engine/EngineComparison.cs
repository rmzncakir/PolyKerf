using System;
using System.Collections.Generic;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;

namespace PolyKerf.Tests.Engine;

/// <summary>Runs the same input through PolyKerf and the C++ original. The results must match point for point, in the
/// same order, except where PolyKerf corrects the original.</summary>
internal static class EngineComparison
{
    /// <summary>Returns null when the engines agree or PolyKerf is right where they don't, and otherwise what differs.</summary>
    /// <param name="input">The input.</param>
    /// <param name="onCorrected">Called when PolyKerf is right and the original wrong.</param>
    public static string? FindDifference(ClipInput input, Action onCorrected)
    {
        (long[] Closed, long[] Open) ours = Run(input), cpp = CppClipper.Run(input);
        (long[] Closed, long[] Open) ourTree = RunTree(input), cppTree = CppClipper.RunTree(input);

        if (Compare("paths", ours, cpp) is { } difference && !IsCorrected(input, ours, cpp)) return difference;

        if (Compare("tree", ourTree, cppTree) is { } treeDifference &&
            !(IsCorrected(input, ourTree, cppTree) && ResultCheck.CountMisplaced(ourTree.Closed, input.ReverseSolution) <=
                ResultCheck.CountMisplaced(cppTree.Closed, input.ReverseSolution)))
        {
            return treeDifference;
        }

        if (!ours.Closed.AsSpan().SequenceEqual(cpp.Closed)) onCorrected();

        return null;
    }

    /// <summary>Whether a result made by a union is right where the original's is wrong.</summary>
    /// <param name="paths">What the union is made of.</param>
    /// <param name="fillRule">Its fill rule.</param>
    /// <param name="ours">The result in the form of <see cref="CppClipper.Run(ClipInput)"/>.</param>
    /// <param name="cpp">The original's.</param>
    public static bool IsCorrected(Paths64 paths, FillRule fillRule, long[] ours, long[] cpp) => ResultCheck.Compare(
        new ClipInput(ClipType.Union, fillRule, [.. paths.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray())], [], []), ours, cpp) > 0;

    private static bool IsCorrected(ClipInput input, (long[] Closed, long[] Open) ours, (long[] Closed, long[] Open) cpp) =>
        ours.Open.AsSpan().SequenceEqual(cpp.Open) && ResultCheck.Compare(input, ours.Closed, cpp.Closed) > 0;

    public static (long[] Closed, long[] Open) Run(ClipInput input)
    {
        var closed = new Paths64();
        var open = new Paths64();

        if (!Prepare(input).Execute(input.Operation, input.FillRule, closed, open)) return ([], []);

        return (Pack(closed), Pack(open));
    }

    public static (long[] Closed, long[] Open) RunTree(ClipInput input, int? pipIndexThreshold = null)
    {
        var tree = new PolyTree64();
        var open = new Paths64();
        Clipper64 clipper = Prepare(input);

        if (pipIndexThreshold is { } threshold) clipper.PipIndexThreshold = threshold;
        if (!clipper.Execute(input.Operation, input.FillRule, tree, open)) return ([], []);

        var data = new List<long> { 0, tree.Count };
        AddChildren(data, tree);
        data[0] = data.Count;
        return ([.. data], Pack(open));
    }

    /// <summary>Returns the same input with an option, a path or a point less.</summary>
    public static IEnumerable<ClipInput> Smaller(ClipInput input)
    {
        if (!input.PreserveCollinear) yield return input with { PreserveCollinear = true };
        if (input.ReverseSolution) yield return input with { ReverseSolution = false };

        foreach (var paths in Smaller(input.OpenSubjects, 2)) yield return input with { OpenSubjects = paths };
        foreach (var paths in Smaller(input.Clips, 3)) yield return input with { Clips = paths };
        foreach (var paths in Smaller(input.Subjects, 3)) yield return input with { Subjects = paths };
    }

    private static IEnumerable<List<(long X, long Y)[]>> Smaller(IReadOnlyList<(long X, long Y)[]> paths, int minPoints)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            int removed = i;
            yield return paths.Where((_, k) => k != removed).ToList();
        }

        for (int i = 0; i < paths.Count; i++)
        {
            for (int j = 0; j < paths[i].Length && paths[i].Length > minPoints; j++)
            {
                int removed = j;
                var copy = paths.ToList();
                copy[i] = paths[i].Where((_, k) => k != removed).ToArray();
                yield return copy;
            }
        }
    }

    private static Clipper64 Prepare(ClipInput input)
    {
        var clipper = new Clipper64
        {
            PreserveCollinear = input.PreserveCollinear,
            ReverseSolution = input.ReverseSolution,
        };

        // an empty list isn't added, as in the C++ exports
        if (input.Subjects.Count > 0) clipper.AddSubject(ClipInput.ToPaths64(input.Subjects));
        if (input.OpenSubjects.Count > 0) clipper.AddOpenSubject(ClipInput.ToPaths64(input.OpenSubjects));
        if (input.Clips.Count > 0) clipper.AddClip(ClipInput.ToPaths64(input.Clips));

        return clipper;
    }

    private static string? Compare(string what, (long[] Closed, long[] Open) ours, (long[] Closed, long[] Open) cpp)
    {
        if (ours.Closed.AsSpan().SequenceEqual(cpp.Closed) && ours.Open.AsSpan().SequenceEqual(cpp.Open)) return null;

        return $"{what}\nPolyKerf: {string.Join(' ', ours.Closed)} | {string.Join(' ', ours.Open)}" +
            $"\nC++:      {string.Join(' ', cpp.Closed)} | {string.Join(' ', cpp.Open)}";
    }

    private static long[] Pack(Paths64 paths) =>
        CppClipper.Pack(paths.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray()).ToList());

    private static void AddChildren(List<long> data, PolyPath parent)
    {
        foreach (PolyPath child in parent)
        {
            Path64 polygon = ((PolyTree64)child).Polygon;
            data.Add(polygon.Count);
            data.Add(child.Count);

            foreach (Point64 pt in polygon)
            {
                data.Add(pt.X);
                data.Add(pt.Y);
            }

            AddChildren(data, child);
        }
    }
}
