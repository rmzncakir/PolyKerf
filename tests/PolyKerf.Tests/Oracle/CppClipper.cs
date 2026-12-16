using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using PolyKerf.Tests.Data;

namespace PolyKerf.Tests.Oracle;

/// <summary>Calls the original C++ Clipper2, built by tests/oracle. Tests skip when it isn't there.</summary>
/// <remarks>Paths travel as flat arrays: [length, path count], then for each path [point count, 0, x, y, x, y, ...].
/// In a tree the 0 is the number of children, and they follow their parent.</remarks>
internal static unsafe partial class CppClipper
{
    private const string Library = "clipper2_oracle";

    public const string SkipReason = "The C++ reference library isn't built, see tests/oracle/README.md.";

    public static bool IsAvailable { get; } =
        NativeLibrary.TryLoad(Library, typeof(CppClipper).Assembly, null, out _);

    public static (long[] Closed, long[] Open) Run(ClipInput input) => Run(input, asTree: false);

    public static (long[] Closed, long[] Open) RunTree(ClipInput input) => Run(input, asTree: true);

    /// <summary>Returns null when the offset failed.</summary>
    public static long[]? Run(OffsetInput input)
    {
        long* solution = null;

        try
        {
            long[] groups = input.Groups.SelectMany(g => new[] { g.Paths.Count, (long)g.JoinType, (long)g.EndType }).ToArray();
            int error;

            fixed (long* p = Pack(input.Groups.SelectMany(g => g.Paths).ToList()), g = groups)
            {
                error = OffsetGroups64(p, g, input.Groups.Count, input.Delta, input.MiterLimit, input.ArcTolerance,
                    input.PreserveCollinear ? (byte)1 : (byte)0, input.ReverseSolution ? (byte)1 : (byte)0, ref solution);
            }

            return error == 0 ? Copy(solution) : null;
        }
        finally
        {
            DisposeArray64(ref solution);
        }
    }

    public static long[] Pack(IReadOnlyCollection<(long X, long Y)[]> paths)
    {
        var data = new List<long> { 0, paths.Count };

        foreach ((long X, long Y)[] path in paths)
        {
            data.Add(path.Length);
            data.Add(0);

            foreach ((long x, long y) in path)
            {
                data.Add(x);
                data.Add(y);
            }
        }

        data[0] = data.Count;
        return [.. data];
    }

    private static (long[] Closed, long[] Open) Run(ClipInput input, bool asTree)
    {
        long* closed = null;
        long* open = null;

        try
        {
            int result;
            byte operation = (byte)input.Operation;
            byte fillRule = (byte)input.FillRule;
            byte collinear = input.PreserveCollinear ? (byte)1 : (byte)0;
            byte reverse = input.ReverseSolution ? (byte)1 : (byte)0;

            fixed (long* s = Pack(input.Subjects), o = Pack(input.OpenSubjects), c = Pack(input.Clips))
            {
                result = asTree
                    ? BooleanOp_PolyTree64(operation, fillRule, s, o, c, ref closed, ref open, collinear, reverse)
                    : BooleanOp64(operation, fillRule, s, o, c, ref closed, ref open, collinear, reverse);
            }

            if (result != 0) throw new InvalidOperationException($"C++ Clipper2 failed with {result}.");

            return (Copy(closed), Copy(open));
        }
        finally
        {
            DisposeArray64(ref closed);
            DisposeArray64(ref open);
        }
    }

    // an empty tree comes back as null
    private static long[] Copy(long* data) => data is null ? [2, 0] : new Span<long>(data, (int)data[0]).ToArray();

    [LibraryImport(Library)]
    private static partial int BooleanOp64(byte clipType, byte fillRule, long* subjects, long* openSubjects,
        long* clips, ref long* solution, ref long* openSolution, byte preserveCollinear, byte reverseSolution);

    [LibraryImport(Library)]
    private static partial int BooleanOp_PolyTree64(byte clipType, byte fillRule, long* subjects, long* openSubjects,
        long* clips, ref long* solution, ref long* openSolution, byte preserveCollinear, byte reverseSolution);

    [LibraryImport(Library)]
    private static partial int OffsetGroups64(long* paths, long* groups, long groupCount, double delta, double miterLimit,
        double arcTolerance, byte preserveCollinear, byte reverseSolution, ref long* solution);

    [LibraryImport(Library)]
    private static partial void DisposeArray64(ref long* array);
}
