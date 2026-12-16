using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PolyKerf.Tests.Oracle;

/// <summary>Calls the original C++ Clipper2, built by tests/oracle. Tests skip when it isn't there.</summary>
internal static unsafe partial class CppClipper
{
    private const string Library = "clipper2_oracle";

    public const string SkipReason = "The C++ reference library isn't built, see tests/oracle/README.md.";

    public static bool IsAvailable { get; } =
        NativeLibrary.TryLoad(Library, typeof(CppClipper).Assembly, null, out _);

    /// <param name="operation">1 intersection, 2 union, 3 difference, 4 xor.</param>
    /// <param name="fillRule">0 even-odd, 1 non-zero, 2 positive, 3 negative.</param>
    public static List<(long X, long Y)[]> BooleanOp(int operation, int fillRule,
        IReadOnlyList<(long X, long Y)[]> subjects, IReadOnlyList<(long X, long Y)[]> clips)
    {
        long* closed = null;
        long* open = null;

        try
        {
            int result;

            fixed (long* s = Pack(subjects), c = Pack(clips))
                result = BooleanOp64((byte)operation, (byte)fillRule, s, null, c, ref closed, ref open, 1, 0);

            if (result != 0) throw new InvalidOperationException($"C++ Clipper2 failed with {result}.");

            return Unpack(closed);
        }
        finally
        {
            DisposeArray64(ref closed);
            DisposeArray64(ref open);
        }
    }

    // [length, path count] then for each path [point count, 0, x, y, x, y, ...]
    private static long[] Pack(IReadOnlyList<(long X, long Y)[]> paths)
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

    private static List<(long X, long Y)[]> Unpack(long* data)
    {
        var paths = new List<(long X, long Y)[]>((int)data[1]);
        long* next = data + 2;

        for (long i = 0; i < data[1]; i++)
        {
            var path = new (long X, long Y)[(int)next[0]];
            next += 2;

            for (int j = 0; j < path.Length; j++, next += 2) path[j] = (next[0], next[1]);

            paths.Add(path);
        }

        return paths;
    }

    [LibraryImport(Library)]
    private static partial int BooleanOp64(byte clipType, byte fillRule, long* subjects, long* openSubjects,
        long* clips, ref long* solution, ref long* openSolution, byte preserveCollinear, byte reverseSolution);

    [LibraryImport(Library)]
    private static partial void DisposeArray64(ref long* array);
}
