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

    public static long[] Run(MinkowskiInput input)
    {
        long* solution = null;

        try
        {
            // a single path starts with its point count
            fixed (long* pattern = &Pack([input.Pattern])[2], path = &Pack([input.Path])[2])
            {
                long* p = pattern, q = path;
                byte isClosed = input.IsClosed ? (byte)1 : (byte)0;
                solution = input.IsSum ? MinkowskiSum64(ref p, ref q, isClosed) : MinkowskiDiff64(ref p, ref q, isClosed);
            }

            return Copy(solution);
        }
        finally
        {
            DisposeArray64(ref solution);
        }
    }

    public static (double Area, Rect64 Bounds) Measure(IReadOnlyCollection<(long X, long Y)[]> paths)
    {
        double area;
        long* bounds = stackalloc long[4];

        fixed (long* p = Pack(paths)) Measure64(p, &area, bounds);

        return (area, new Rect64(bounds[0], bounds[1], bounds[2], bounds[3]));
    }

    public static (double Area, RectD Bounds) Measure(PathsD paths)
    {
        double area;
        double* bounds = stackalloc double[4];

        fixed (double* p = Pack(paths)) MeasureD(p, &area, bounds);

        return (area, new RectD(bounds[0], bounds[1], bounds[2], bounds[3]));
    }

    public static long[] Simplify(IReadOnlyCollection<(long X, long Y)[]> paths, double epsilon)
    {
        long* solution = null;

        fixed (long* p = Pack(paths)) Simplify64(p, epsilon, ref solution);

        return Take(solution);
    }

    public static double[] Simplify(PathsD paths, double epsilon)
    {
        double* solution = null;

        fixed (double* p = Pack(paths)) SimplifyD(p, epsilon, ref solution);

        return Take(solution);
    }

    public static long[] Translate(IReadOnlyCollection<(long X, long Y)[]> paths, long dx, long dy)
    {
        long* solution = null;

        fixed (long* p = Pack(paths)) Translate64(p, dx, dy, ref solution);

        return Take(solution);
    }

    public static double[] Translate(PathsD paths, double dx, double dy)
    {
        double* solution = null;

        fixed (double* p = Pack(paths)) TranslateD(p, dx, dy, ref solution);

        return Take(solution);
    }

    public static double[] Pack(PathsD paths)
    {
        var data = new List<double> { 0, paths.Count };

        foreach (PathD path in paths)
        {
            data.Add(path.Count);
            data.Add(0);

            foreach (PointD pt in path)
            {
                data.Add(pt.x);
                data.Add(pt.y);
            }
        }

        data[0] = data.Count;
        return [.. data];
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

    private static long[] Take(long* solution)
    {
        long[] result = Copy(solution);
        DisposeArray64(ref solution);
        return result;
    }

    private static double[] Take(double* solution)
    {
        double[] result = solution is null ? [2, 0] : new Span<double>(solution, (int)solution[0]).ToArray();
        DisposeArrayD(ref solution);
        return result;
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
    private static partial long* MinkowskiSum64(ref long* pattern, ref long* path, byte isClosed);

    [LibraryImport(Library)]
    private static partial long* MinkowskiDiff64(ref long* pattern, ref long* path, byte isClosed);

    [LibraryImport(Library)]
    private static partial void Measure64(long* paths, double* area, long* bounds);

    [LibraryImport(Library)]
    private static partial void MeasureD(double* paths, double* area, double* bounds);

    [LibraryImport(Library)]
    private static partial void Simplify64(long* paths, double epsilon, ref long* solution);

    [LibraryImport(Library)]
    private static partial void SimplifyD(double* paths, double epsilon, ref double* solution);

    [LibraryImport(Library)]
    private static partial void Translate64(long* paths, long dx, long dy, ref long* solution);

    [LibraryImport(Library)]
    private static partial void TranslateD(double* paths, double dx, double dy, ref double* solution);

    [LibraryImport(Library)]
    private static partial void DisposeArray64(ref long* array);

    [LibraryImport(Library)]
    private static partial void DisposeArrayD(ref double* array);
}
