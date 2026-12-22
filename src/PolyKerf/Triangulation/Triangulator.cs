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
/// 21 (1997), for filling the space beside an edge; S. W. Sloan, "A fast algorithm for generating constrained Delaunay
/// triangulations", Computers &amp; Structures 47 (1993), for putting the edges in first and improving the triangles
/// afterwards; and J. R. Shewchuk, "Adaptive precision floating-point arithmetic and fast robust geometric predicates",
/// Discrete &amp; Computational Geometry 18 (1997), for the limit on the rounding error when a point is tested against a
/// circle. The code was written from these papers.</para>
/// <para>An instance is used once.</para>
/// </remarks>
internal sealed partial class Triangulator(bool useDelaunay)
{
    private TriangleMesh _mesh = null!;
    private Point64[] _points = [];
    private long _stepsLeft;
    private long _checksLeft;
    private int _wrongFace = -1; // a half-edge of a face that the polygons wind around more than once, or the wrong way
    private readonly List<int> _picked = []; // for each triangle of the solution, the half-edge it starts with

    /// <summary>The number of steps taken, for the tests.</summary>
    internal long Steps => MaxSteps - _stepsLeft + MaxChecks - _checksLeft + _mesh.Swaps;

    /// <summary>The number of edges that were moved to a point beside them, for the tests.</summary>
    internal int Repairs { get; private set; }

    // A piece of an edge crosses each edge of the mesh at most once and turns around its ends, which takes fewer than 5
    // steps for each point. Edges put in against the order they come in can need that many. The limit is more than all of
    // them together can, so that no valid input reaches it, but none can keep it busy for ever either.
    private long MaxSteps => 10_000 + (1_000L * _points.Length) + (6L * _points.Length * _segments.Count);

    // The proof that what's left over is thin can take a number of steps that grows with the square of the points. It
    // gives up sooner, and the paths count as intersecting.
    private long MaxChecks => 10_000 + (1_000L * _points.Length);

    /// <summary>Triangulates the polygons. The solution receives the triangles, if there are any.</summary>
    public TriangulateResult Execute(Paths64 paths, Paths64 solution)
    {
        ReadPaths(paths);
        _stepsLeft = MaxSteps;
        _checksLeft = MaxChecks;
        _mesh = new TriangleMesh(_points);

        if (!_mesh.Build()) return TriangulateResult.NoPolygons;

        TriangulateResult result = AddConstraints();

        if (result != TriangulateResult.Success) return result;
        if (useDelaunay) _mesh.Improve();

        result = PickTriangles(paths, solution);

        // The mesh doesn't vouch for itself. What's returned is checked against the paths, and so is anything the mesh tells
        // the check.
        if (result == TriangulateResult.Success && !IsProven(paths, solution)) result = TriangulateResult.Fail;
        if (result != TriangulateResult.Success) solution.Clear();

        return result;
    }

    /// <summary>Whether the triangles are shown to cover the polygons, or the polygons shown not to be valid input. Only
    /// then may they be covered nearly, as after a repair or with slivers left out.</summary>
    private bool IsProven(Paths64 paths, Paths64 triangles)
    {
        if (CoverCheck.Covers(paths, triangles, GetPairs(paths))) return true;

        if (_crossing is var (first, second) && CoverCheck.Cross(paths, _points[_segments[first].From],
            _points[_segments[first].To], _points[_segments[second].From], _points[_segments[second].To]))
        {
            return true;
        }

        if (_wrongFace >= 0 && CoverCheck.WindsWrong(paths, _points[_mesh.Origin(_wrongFace)],
            _points[_mesh.End(_wrongFace)], _points[_mesh.Apex(_wrongFace)]))
        {
            return true;
        }

        // in case a pair was wrong, though none has been
        return CoverCheck.Covers(paths, triangles);
    }

    /// <summary>Tells the check which sides of the triangles, and which edges of the paths, cancel each other: the two sides
    /// of an edge of the mesh, and a side with the edge of the input it's all of.</summary>
    /// <remarks>A wrong or missing pair only makes the check slower, so the tests look at them too.</remarks>
    internal int[] GetPairs(Paths64 paths)
    {
        int sides = 3 * _picked.Count, count = sides;

        foreach (Path64 path in paths) count += path.Count;

        var pairs = new int[count];
        var sideOf = new int[_mesh.HalfEdgeCount];

        Array.Fill(pairs, -1);
        Array.Fill(sideOf, -1);

        // the first side of a triangle is the half-edge it was picked by, and the others follow
        for (int t = 0; t < _picked.Count; t++)
        {
            for (int k = 0, h = _picked[t]; k < 3; k++, h = _mesh.Next(h)) sideOf[h] = (3 * t) + k;
        }

        for (int t = 0; t < _picked.Count; t++)
        {
            for (int k = 0, h = _picked[t]; k < 3; k++, h = _mesh.Next(h))
            {
                int i = (3 * t) + k, first = _firstPiece[h >> 1];

                if (sideOf[h ^ 1] >= 0)
                {
                    pairs[i] = sideOf[h ^ 1];
                }
                else if (first >= 0 && _pieces[first] is { Next: < 0 } piece &&
                    _segments[piece.Segment] == (piece.From, piece.To))
                {
                    int edge = sides + _segmentEdges[piece.Segment];
                    (pairs[i], pairs[edge]) = (edge, i);
                }
            }
        }

        return pairs;
    }

    /// <summary>Takes the triangles that the polygons wind around, and checks exactly that they're the right ones.</summary>
    /// <remarks>All faces turn the same way, so they can't overlap. The winding changes by the right amount at every edge,
    /// and the faces together have the polygons' area, so none of the polygons' edges got lost.</remarks>
    private TriangulateResult PickTriangles(Paths64 paths, Paths64 solution)
    {
        Int128 expected = _repairedArea, actual = 0;

        foreach (Path64 path in paths) expected += TwiceArea(path);

        int[] windings = GetWindings();
        int inside = expected < 0 ? -1 : 1;

        _picked.Capacity = windings.Length / 3;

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
            {
                solution.Add([_points[_mesh.Origin(h)], _points[_mesh.Origin(h1)], _points[_mesh.Origin(h2)]]);
                _picked.Add(h);
            }
        }

        if (actual != expected) return TriangulateResult.Fail;
        if (solution.Count == 0) return TriangulateResult.NoPolygons;

        return IsRestThin(windings, inside) ? TriangulateResult.Success : TriangulateResult.PathsIntersect;
    }

    /// <summary>Whether what the polygons wind around more than once, or the wrong way, is so thin that rounding can have
    /// led to it. A union can, for example, turn a sliver inside out when it rounds its corners.</summary>
    /// <remarks>No point of it may be farther from the polygons' edges than a repair can move one.</remarks>
    private bool IsRestThin(int[] windings, int inside)
    {
        var outline = new List<int>();

        for (int h = 0; h < windings.Length; h++)
        {
            if (IsWrong(h) && windings[h] != windings[h ^ 1]) outline.Add(h);
        }

        for (int h = 0; h < windings.Length; h++)
        {
            int h1 = _mesh.Next(h), h2 = _mesh.Next(h1);

            if (!IsWrong(h) || h > h1 || h > h2) continue;

            if (_wrongFace < 0) _wrongFace = h;
            if (IsThinFrom(h) || IsThinFrom(h1) || IsThinFrom(h2)) continue;

            // relative to a corner, for the sake of accuracy
            Point64 origin = _points[_mesh.Origin(h)];
            PointD b = Subtract(_points[_mesh.Origin(h1)], origin), c = Subtract(_points[_mesh.Origin(h2)], origin);

            if (!IsNear(outline, origin, default, b, c)) return false;
        }

        return true;

        bool IsWrong(int h) => windings[h] != 0 && windings[h] != inside;

        bool IsThinFrom(int h) => windings[h] != windings[h ^ 1] && GetWidth(h) <= MaxRepair;
    }

    /// <summary>Whether every point of a triangle is near one of some edges. Cuts it in two until each part is near a single
    /// one.</summary>
    private bool IsNear(List<int> edges, Point64 origin, PointD a, PointD b, PointD c)
    {
        foreach (int h in edges)
        {
            if (--_checksLeft < 0) return false;

            PointD from = Subtract(_points[_mesh.Origin(h)], origin), to = Subtract(_points[_mesh.End(h)], origin);

            // the corners are the farthest points
            if (IsNearSegment(a, from, to) && IsNearSegment(b, from, to) && IsNearSegment(c, from, to)) return true;
        }

        double ab = GetLength(a, b), bc = GetLength(b, c), ca = GetLength(c, a), longest = Math.Max(ab, Math.Max(bc, ca));

        if (longest < MaxRepair / 4) return false;
        if (bc == longest) (a, b, c) = (b, c, a);
        else if (ca == longest) (a, b, c) = (c, a, b);

        var middle = new PointD((a.x + b.x) / 2, (a.y + b.y) / 2);

        // with very large coordinates there can be nothing in between
        if (middle == a || middle == b) return false;

        return IsNear(edges, origin, a, middle, c) && IsNear(edges, origin, middle, b, c);
    }

    private static bool IsNearSegment(PointD pt, PointD from, PointD to)
    {
        double dx = to.x - from.x, dy = to.y - from.y, px = pt.x - from.x, py = pt.y - from.y;
        double at = Math.Clamp(((px * dx) + (py * dy)) / ((dx * dx) + (dy * dy)), 0, 1);

        // more than what rounding can be responsible for, which only matters for very large coordinates
        double error = (Math.Abs(from.x) + Math.Abs(from.y) + Math.Abs(px) + Math.Abs(py)) * 1e-15;
        return GetLength(new PointD(px, py), new PointD(at * dx, at * dy)) + error <= MaxRepair;
    }

    private static PointD Subtract(Point64 a, Point64 b) => new(a.X - b.X, a.Y - b.Y);

    private static double GetLength(PointD a, PointD b) => Math.Sqrt(((a.x - b.x) * (a.x - b.x)) + ((a.y - b.y) * (a.y - b.y)));

    // how far the points of the triangle to the left of a half-edge can be from it
    private double GetWidth(int h)
    {
        Point64 a = _points[_mesh.Origin(h)], b = _points[_mesh.End(h)], apex = _points[_mesh.Apex(h)];

        if (!IsBefore(a, b, a, apex)) return Math.Sqrt(Geometry.DistanceSqr(a, apex));
        if (!IsBefore(a, b, apex, b)) return Math.Sqrt(Geometry.DistanceSqr(b, apex));

        return (double)TwiceArea(h) / Math.Sqrt(Geometry.DistanceSqr(a, b));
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
