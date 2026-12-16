/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.offset.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)            *
*******************************************************************************/

namespace PolyKerf;

/// <summary>The shape of an offset's convex corners.</summary>
public enum JoinType
{
    /// <summary>Corners are cut off square at the offset distance.</summary>
    Square,

    /// <summary>Corners are cut off straight from one offset edge to the next, so nearer than the offset
    /// distance.</summary>
    Bevel,

    /// <summary>Corners are arcs, made of short edges.</summary>
    Round,

    /// <summary>Edges are extended until they meet. A corner that would reach beyond the miter limit is cut off as with
    /// <see cref="Square"/>.</summary>
    Miter,
}

/// <summary>Whether paths are closed, and if not, the shape of an offset's ends.</summary>
public enum EndType
{
    /// <summary>The paths are polygons, and their filled side grows or shrinks.</summary>
    Polygon,

    /// <summary>The paths are closed lines, which are widened to both sides.</summary>
    Joined,

    /// <summary>The paths are open lines, and their ends are cut off square without extending them.</summary>
    Butt,

    /// <summary>The paths are open lines, and their ends are extended by the offset distance and cut off
    /// square.</summary>
    Square,

    /// <summary>The paths are open lines, and their ends are extended by half a circle.</summary>
    Round,
}
