/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.core.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)              *
*******************************************************************************/

using System;

namespace PolyKerf;

/// <summary>A point with floating point coordinates.</summary>
/// <param name="x">The horizontal coordinate.</param>
/// <param name="y">The vertical coordinate.</param>
public struct PointD(double x, double y) : IEquatable<PointD>
{
    /// <summary>The horizontal coordinate.</summary>
    public double x = x;

    /// <summary>The vertical coordinate.</summary>
    public double y = y;

    /// <summary>Creates a point from an integer one.</summary>
    /// <param name="point">The point to convert.</param>
    public PointD(Point64 point) : this(point.X, point.Y)
    {
    }

    /// <summary>Compares two points exactly, without a tolerance.</summary>
    public static bool operator ==(PointD left, PointD right) => left.x == right.x && left.y == right.y;

    /// <summary>Compares two points exactly, without a tolerance.</summary>
    public static bool operator !=(PointD left, PointD right) => !(left == right);

    /// <inheritdoc/>
    public readonly bool Equals(PointD other) => x.Equals(other.x) && y.Equals(other.y);

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is PointD other && Equals(other);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(x, y);

    /// <summary>Returns the coordinates as <c>x,y</c>, the same in every culture.</summary>
    public override readonly string ToString() => FormattableString.Invariant($"{x},{y}");
}
