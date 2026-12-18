/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.triangulation.h, Clipper2 C++ 2.0 (commit 4be46556)     *
*******************************************************************************/

namespace PolyKerf;

/// <summary>Whether a triangulation succeeded. Only then are there any triangles.</summary>
public enum TriangulateResult
{
    /// <summary>The triangles cover the polygons. If the paths are as
    /// <see cref="Clipper.Triangulate(Paths64, out Paths64, bool)"/> asks, this has been proven for the result before it was
    /// returned.</summary>
    Success,

    /// <summary>The triangulation took far more steps than it can need, or its result couldn't be proven right. No input
    /// is known that leads to this.</summary>
    Fail,

    /// <summary>The paths cover no area.</summary>
    NoPolygons,

    /// <summary>Polygons overlap or wind the wrong way, for example where edges cross, somewhere two units or more from
    /// their edges. A union of the paths removes this.</summary>
    PathsIntersect,
}
