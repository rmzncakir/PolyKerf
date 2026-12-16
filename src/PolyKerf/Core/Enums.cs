/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.core.h and clipper.engine.h, Clipper2 C++ 3.0           *
*              (commit 7f9b3ac6)                                               *
*******************************************************************************/

namespace PolyKerf;

/// <summary>Decides which regions count as filled, from how often the paths wind around them.</summary>
public enum FillRule
{
    /// <summary>Regions with an odd winding number are filled.</summary>
    EvenOdd,

    /// <summary>Regions with a winding number other than zero are filled.</summary>
    NonZero,

    /// <summary>Regions with a winding number above zero are filled.</summary>
    Positive,

    /// <summary>Regions with a winding number below zero are filled.</summary>
    Negative,
}

/// <summary>The boolean operation to run.</summary>
public enum ClipType
{
    /// <summary>No operation; the result is empty.</summary>
    NoClip,

    /// <summary>The regions covered by both the subjects and the clips.</summary>
    Intersection,

    /// <summary>The regions covered by the subjects, the clips or both.</summary>
    Union,

    /// <summary>The regions covered by the subjects but not by the clips.</summary>
    Difference,

    /// <summary>The regions covered by either the subjects or the clips, but not both.</summary>
    Xor,
}

internal enum PathType
{
    Subject,
    Clip,
}

internal enum PointInPolygonResult
{
    IsOn,
    IsInside,
    IsOutside,
}
