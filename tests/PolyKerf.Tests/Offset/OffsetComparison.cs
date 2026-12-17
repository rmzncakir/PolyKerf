using System;
using System.Collections.Generic;
using System.Linq;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Engine;
using PolyKerf.Tests.Oracle;

namespace PolyKerf.Tests.Offset;

/// <summary>Runs the same offset through PolyKerf and the C++ original. The results must match point for point, in the
/// same order, except where PolyKerf corrects the original's union.</summary>
internal static class OffsetComparison
{
    /// <summary>Returns null when the engines agree or PolyKerf is right where they don't, and otherwise what differs.</summary>
    /// <param name="input">The input.</param>
    /// <param name="onCorrected">Called when PolyKerf is right and the original wrong.</param>
    public static string? FindDifference(OffsetInput input, Action onCorrected)
    {
        long[]? ours = Run(input), cpp = CppClipper.Run(input);

        if (ours is null ? cpp is null : cpp is not null && ours.AsSpan().SequenceEqual(cpp)) return null;

        if (ours is not null && cpp is not null &&
            EngineComparison.IsCorrected(Prepare(input).GetRawPaths(input.Delta), FillRule.Positive, ours, cpp))
        {
            onCorrected();
            return null;
        }

        return $"offset\nPolyKerf: {Show(ours)}\nC++:      {Show(cpp)}";

        static string Show(long[]? result) => result is null ? "refused" : string.Join(' ', result);
    }

    /// <summary>Returns null when the offset is refused.</summary>
    public static long[]? Run(OffsetInput input)
    {
        var solution = new Paths64();

        try
        {
            Prepare(input).Execute(input.Delta, solution);
        }
        catch (ArgumentOutOfRangeException e) when (e.ParamName == "delta")
        {
            return null;
        }

        return CppClipper.Pack(solution.Select(path => path.Select(pt => (pt.X, pt.Y)).ToArray()).ToList());
    }

    private static ClipperOffset Prepare(OffsetInput input)
    {
        var offset = new ClipperOffset(input.MiterLimit, input.ArcTolerance, input.PreserveCollinear, input.ReverseSolution);

        foreach (OffsetPaths group in input.Groups)
            offset.AddPaths(ClipInput.ToPaths64(group.Paths), group.JoinType, group.EndType);

        return offset;
    }

    /// <summary>Returns the same input with a path, or a point, less.</summary>
    public static IEnumerable<OffsetInput> Smaller(OffsetInput input)
    {
        for (int g = 0; g < input.Groups.Count; g++)
        {
            OffsetPaths group = input.Groups[g];

            OffsetInput With(OffsetPaths? changed) => input with
            {
                Groups = input.Groups.SelectMany(
                    (old, i) => i != g ? [old] : changed is null ? Array.Empty<OffsetPaths>() : [changed]).ToList(),
            };

            if (input.Groups.Count > 1) yield return With(null);

            for (int p = 0; p < group.Paths.Count; p++)
            {
                int removed = p;

                if (group.Paths.Count > 1)
                    yield return With(group with { Paths = group.Paths.Where((_, i) => i != removed).ToList() });

                for (int k = 0; k < group.Paths[p].Length && group.Paths[p].Length > 1; k++)
                {
                    int point = k;
                    var paths = group.Paths.ToList();
                    paths[p] = paths[p].Where((_, i) => i != point).ToArray();
                    yield return With(group with { Paths = paths });
                }
            }
        }
    }
}
