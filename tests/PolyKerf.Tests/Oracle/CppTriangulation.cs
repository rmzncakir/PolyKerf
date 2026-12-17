using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PolyKerf.Tests.Oracle;

/// <summary>Calls the triangulation of C++ Clipper2 2.0, the last version that had one. Tests skip when it isn't
/// there.</summary>
internal static unsafe partial class CppTriangulation
{
    private const string Library = "clipper2_triangulation";

    public const string SkipReason = "The C++ triangulation isn't built, see tests/oracle/README.md.";

    /// <summary>The result when the original breaks in a way it doesn't handle itself.</summary>
    public const int Broken = -1;

    public static bool IsAvailable { get; } =
        NativeLibrary.TryLoad(Library, typeof(CppTriangulation).Assembly, null, out _);

    /// <summary>Only for input that PolyKerf finished with. The original loops for ever on some, and can't be
    /// stopped.</summary>
    public static (int Result, long[] Triangles) Run(IReadOnlyCollection<(long X, long Y)[]> paths, bool useDelaunay)
    {
        long* solution = null;

        fixed (long* p = CppClipper.Pack(paths))
        {
            int result = TriangulatePaths64(p, useDelaunay ? (byte)1 : (byte)0, ref solution);
            long[] triangles = CppClipper.Copy(solution);
            DisposeTriangles(ref solution);
            return (result, triangles);
        }
    }

    [LibraryImport(Library)]
    private static partial int TriangulatePaths64(long* paths, byte useDelaunay, ref long* solution);

    [LibraryImport(Library)]
    private static partial void DisposeTriangles(ref long* paths);
}
