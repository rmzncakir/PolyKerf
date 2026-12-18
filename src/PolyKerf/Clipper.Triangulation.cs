/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. The functions are    *
*              those of clipper.triangulation.h, Clipper2 C++ 2.0 (commit      *
*              4be46556), but what they do is PolyKerf's own                   *
*******************************************************************************/

using System;

namespace PolyKerf;

/// <content>Triangulation.</content>
public static partial class Clipper
{
    /// <summary>Cuts polygons into triangles that use only the polygons' own points.</summary>
    /// <remarks>If the paths are as described below, a result of <see cref="TriangulateResult.Success"/> is proven
    /// right. Before it's returned, a check with integers that reads only the paths and the triangles shows that each
    /// point inside the polygons is in exactly one triangle and each point outside in none. Why the check is enough is
    /// in docs/triangulation.md in the repository. Other paths also get <see cref="TriangulateResult.Success"/> when
    /// the check proves that two of their edges cross, or that they wind around some point twice or the wrong way, and
    /// the triangles then cover them nearly, as follows. Edges may cross by up to two units, since the result of a
    /// union can have such edges after rounding. One of them is then led through the end of the other. Where the
    /// polygons overlap or wind the wrong way, a region whose every point is less than two units from an edge, as
    /// repaired, is covered once or left out. If the result is <see cref="TriangulateResult.PathsIntersect"/>, a union
    /// with <see cref="FillRule.NonZero"/> removes the rest.</remarks>
    /// <param name="paths">The polygons. Outers may be wound either way, but all the same way, with their holes the other
    /// way. They may touch, but not cross themselves or each other.</param>
    /// <param name="solution">Receives the triangles, each with a positive <see cref="Area(Path64)"/>, whichever way the
    /// polygons are wound. It's empty unless the result is
    /// <see cref="TriangulateResult.Success"/>.</param>
    /// <param name="useDelaunay">Whether to prefer triangles without very sharp corners.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is too large.</exception>
    public static TriangulateResult Triangulate(Paths64 paths, out Paths64 solution, bool useDelaunay = true)
    {
        ArgumentNullException.ThrowIfNull(paths);

        foreach (Path64 path in paths) Geometry.CheckRange(path, nameof(paths));

        solution = [];
        return new Triangulator(useDelaunay).Execute(paths, solution);
    }

    /// <summary>Cuts polygons into triangles that use only the polygons' own points, rounded to the kept
    /// decimals.</summary>
    /// <remarks>If the paths, rounded to the kept decimals, are as described below, a result of
    /// <see cref="TriangulateResult.Success"/> is proven right, as for
    /// <see cref="Triangulate(Paths64, out Paths64, bool)"/>. Edges may cross by up to two units of the last decimal
    /// that's kept, since the result of a union can have such edges after rounding. One of them is then led through the
    /// end of the other. If the result is <see cref="TriangulateResult.PathsIntersect"/>, a union with
    /// <see cref="FillRule.NonZero"/> removes the crossings.</remarks>
    /// <param name="paths">The polygons. Outers may be wound either way, but all the same way, with their holes the other
    /// way. They may touch, but not cross themselves or each other.</param>
    /// <param name="decimalPlaces">The number of decimals to keep, from -8 to 8.</param>
    /// <param name="solution">Receives the triangles, each with a positive <see cref="Area(PathD)"/>, whichever way the
    /// polygons are wound. It's empty unless the result is
    /// <see cref="TriangulateResult.Success"/>.</param>
    /// <param name="useDelaunay">Whether to prefer triangles without very sharp corners.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number or is too large, or the number of
    /// decimals isn't from -8 to 8.</exception>
    public static TriangulateResult Triangulate(PathsD paths, int decimalPlaces, out PathsD solution,
        bool useDelaunay = true)
    {
        var scale = new DecimalScale(decimalPlaces);
        TriangulateResult result = Triangulate(scale.ToPaths64(paths, nameof(paths)), out Paths64 triangles, useDelaunay);
        solution = scale.ToPathsD(triangles);
        return result;
    }
}
