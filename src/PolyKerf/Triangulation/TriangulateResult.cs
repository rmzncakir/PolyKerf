/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.triangulation.h, Clipper2 C++ 2.0 (commit 4be46556)     *
*******************************************************************************/

namespace PolyKerf;

/// <summary>Whether a triangulation succeeded. Only then are there any triangles.</summary>
public enum TriangulateResult
{
    /// <summary>The triangles cover the polygons.</summary>
    Success,

    /// <summary>The triangulation took too many steps, or didn't pass its own check. No input is known that leads to
    /// this.</summary>
    Fail,

    /// <summary>There is no path with three or more points that aren't on one line.</summary>
    NoPolygons,

    /// <summary>Edges cross each other by more than rounding explains, or polygons overlap. A union of the paths removes
    /// both.</summary>
    PathsIntersect,
}
