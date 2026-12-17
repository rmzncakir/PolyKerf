using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <summary>Cuts polygons into triangles, by a constrained Delaunay triangulation.</summary>
/// <remarks>
/// <para>First all points are connected to triangles, whatever the polygons look like. Then the polygons' edges are put in.
/// Each takes the place of those that cross it, and what's beside it is filled again. Then diagonals are swapped, to get rid of
/// thin triangles. At last the triangles that the polygons wind around are picked out.</para>
/// <para>The methods are from L. Guibas and J. Stolfi, "Primitives for the manipulation of general subdivisions and the
/// computation of Voronoi diagrams", ACM Transactions on Graphics 4 (1985), for connecting the points by halves; M. V.
/// Anglada, "An improved incremental algorithm for constructing restricted Delaunay triangulations", Computers &amp; Graphics
/// 21 (1997), for filling the space beside an edge; and S. W. Sloan, "A fast algorithm for generating constrained Delaunay
/// triangulations", Computers &amp; Structures 47 (1993), for putting the edges in first and improving the triangles
/// afterwards. The code isn't taken from Clipper2 or any other implementation.</para>
/// <para>An instance is used once.</para>
/// </remarks>
internal sealed partial class Triangulator(bool useDelaunay)
{
    private TriangleMesh _mesh = null!;
    private Point64[] _points = [];
    private long _stepsLeft;

    /// <summary>The number of steps taken, for the tests.</summary>
    internal long Steps { get; private set; }

    /// <summary>The number of edges that were moved to a point beside them, for the tests.</summary>
    internal int Repairs { get; private set; }

    /// <param name="paths">The polygons.</param>
    /// <param name="solution">Receives the triangles, if there are any.</param>
    public TriangulateResult Execute(Paths64 paths, Paths64 solution)
    {
        ReadPaths(paths);
        long maxSteps = 10_000 + (1_000L * _points.Length);
        _stepsLeft = maxSteps;
        _mesh = new TriangleMesh(_points);

        if (!_mesh.Build()) return TriangulateResult.NoPolygons;

        TriangulateResult result = AddConstraints();
        Steps = maxSteps - _stepsLeft;

        if (result != TriangulateResult.Success) return result;
        if (useDelaunay) _mesh.Improve();

        result = PickTriangles(paths, solution);

        if (result != TriangulateResult.Success) solution.Clear();

        return result;
    }

    /// <summary>Takes the triangles that the polygons wind around, and proves that they're the right ones.</summary>
    /// <remarks>All faces turn the same way, so they can't overlap. The winding changes by the right amount at every edge,
    /// and the faces together have the polygons' area, so none of the polygons' edges got lost.</remarks>
    private TriangulateResult PickTriangles(Paths64 paths, Paths64 solution)
    {
        Int128 expected = _repairedArea, actual = 0;

        foreach (Path64 path in paths) expected += TwiceArea(path);

        int[] windings = GetWindings();
        int inside = expected < 0 ? -1 : 1;

        for (int h = 0; h < windings.Length; h++)
        {
            if (windings[h] - windings[h ^ 1] != GetWeight(h)) return TriangulateResult.Fail;

            // each triangle once, from its first half-edge
            int h1 = _mesh.Next(h), h2 = _mesh.Next(h1);

            if (_mesh.IsOuter(h) || h > h1 || h > h2) continue;

            Int128 area = TwiceArea(h);

            if (area <= 0) return TriangulateResult.Fail;

            actual += area * windings[h];

            if (windings[h] * inside > 0)
                solution.Add([_points[_mesh.Origin(h)], _points[_mesh.Origin(h1)], _points[_mesh.Origin(h2)]]);
        }

        if (actual != expected) return TriangulateResult.Fail;
        if (solution.Count == 0) return TriangulateResult.NoPolygons;

        return IsRestThin(windings, inside) ? TriangulateResult.Success : TriangulateResult.PathsIntersect;
    }

    /// <summary>Whether what the polygons wind around more than once, or the wrong way, is so thin that rounding can have
    /// led to it. A union can, for example, turn a sliver inside out when it rounds its corners.</summary>
    private bool IsRestThin(int[] windings, int inside)
    {
        if (!Array.Exists(windings, winding => winding != 0 && winding != inside)) return true;

        var isKnown = new bool[windings.Length];
        var waiting = new Stack<int>();

        for (int i = 0; i < windings.Length; i++)
        {
            if (!IsWrong(i) || isKnown[i]) continue;

            // a region of such triangles
            Int128 regionArea = 0;
            double regionOutline = 0;
            waiting.Push(i);

            while (waiting.TryPop(out int h))
            {
                if (isKnown[h]) continue;

                Int128 area = TwiceArea(h);
                double outline = 0;

                for (int side = 0; side < 3; side++)
                {
                    isKnown[h] = true;
                    double length = Math.Sqrt(Geometry.DistanceSqr(_points[_mesh.Origin(h)], _points[_mesh.End(h)]));
                    outline += length;

                    if (IsWrong(h ^ 1)) waiting.Push(h ^ 1);
                    else regionOutline += length;

                    h = _mesh.Next(h);
                }

                // a thin region can't have a wide triangle, but a wide one can consist of thin triangles
                if ((double)area > outline * MaxRepair) return false;

                regionArea += area;
            }

            if ((double)regionArea > regionOutline * MaxRepair) return false;
        }

        return true;

        bool IsWrong(int h) => windings[h] != 0 && windings[h] != inside;
    }

    // how often the polygons wind around the face to the left of each half-edge
    private int[] GetWindings()
    {
        var windings = new int[_mesh.HalfEdgeCount];
        var isKnown = new bool[_mesh.HalfEdgeCount];
        var waiting = new Stack<int>();

        for (int h = 0; h < windings.Length; h++)
        {
            // nothing winds around the outside
            if (_mesh.IsOuter(h)) isKnown[h] = true;
            if (_mesh.IsOuter(h)) waiting.Push(h);
        }

        while (waiting.TryPop(out int h))
        {
            int t = h ^ 1;

            if (isKnown[t]) continue;

            // the side to the left of an edge is wound around once more than that to the right
            int winding = windings[h] + GetWeight(t);

            for (int i = 0; i < 3; i++)
            {
                windings[t] = winding;
                isKnown[t] = true;
                waiting.Push(t);
                t = _mesh.Next(t);
            }
        }

        return windings;
    }

    // of the triangle to the left of a half-edge
    private Int128 TwiceArea(int h) =>
        CrossProduct(_points[_mesh.Origin(h)], _points[_mesh.End(h)], _points[_mesh.Apex(h)]);

    private static Int128 TwiceArea(Path64 path)
    {
        Int128 sum = 0;

        // relative to the first point, or very large coordinates could overflow
        for (int i = 1; i + 1 < path.Count; i++) sum += CrossProduct(path[0], path[i], path[i + 1]);

        return sum;
    }

    private static Int128 CrossProduct(Point64 a, Point64 b, Point64 c) =>
        ((Int128)(b.X - a.X) * (c.Y - a.Y)) - ((Int128)(b.Y - a.Y) * (c.X - a.X));
}
