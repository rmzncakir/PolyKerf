/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.core.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)              *
*******************************************************************************/

using System.Collections.Generic;

namespace PolyKerf;

/// <summary>A list of points: the outline of a polygon, or an open line.</summary>
public class Path64 : List<Point64>
{
    /// <summary>Creates an empty path.</summary>
    public Path64()
    {
    }

    /// <summary>Creates an empty path with room for the given number of points.</summary>
    /// <param name="capacity">The number of points to reserve.</param>
    public Path64(int capacity) : base(capacity)
    {
    }

    /// <summary>Creates a path from existing points.</summary>
    /// <param name="path">The points to copy.</param>
    public Path64(IEnumerable<Point64> path) : base(path)
    {
    }

    /// <summary>Returns the points as <c>x,y, x,y</c>, the same in every culture.</summary>
    public override string ToString() => string.Join(", ", this);
}

/// <summary>A list of paths. Together they can describe polygons with holes.</summary>
public class Paths64 : List<Path64>
{
    /// <summary>Creates an empty list.</summary>
    public Paths64()
    {
    }

    /// <summary>Creates an empty list with room for the given number of paths.</summary>
    /// <param name="capacity">The number of paths to reserve.</param>
    public Paths64(int capacity) : base(capacity)
    {
    }

    /// <summary>Creates a list from existing paths. The paths themselves aren't copied.</summary>
    /// <param name="paths">The paths to add.</param>
    public Paths64(IEnumerable<Path64> paths) : base(paths)
    {
    }

    /// <summary>Returns one path per line, the same in every culture.</summary>
    public override string ToString() => string.Join('\n', this);
}
