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

/// <summary>A point with integer coordinates.</summary>
/// <param name="x">The horizontal coordinate.</param>
/// <param name="y">The vertical coordinate.</param>
public struct Point64(long x, long y) : IEquatable<Point64>
{
    /// <summary>The horizontal coordinate.</summary>
    public long X = x;

    /// <summary>The vertical coordinate.</summary>
    public long Y = y;

    /// <summary>Creates a point from floating point coordinates, rounding halves away from zero.</summary>
    /// <param name="x">The horizontal coordinate.</param>
    /// <param name="y">The vertical coordinate.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number.</exception>
    public Point64(double x, double y) : this(Round(x, nameof(x)), Round(y, nameof(y)))
    {
    }

    /// <summary>Creates a point from a floating point one, rounding halves away from zero.</summary>
    /// <param name="point">The point to round.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number.</exception>
    public Point64(PointD point) : this(Round(point.x, nameof(point)), Round(point.y, nameof(point)))
    {
    }

    /// <summary>Compares two points.</summary>
    public static bool operator ==(Point64 left, Point64 right) => left.X == right.X && left.Y == right.Y;

    /// <summary>Compares two points.</summary>
    public static bool operator !=(Point64 left, Point64 right) => !(left == right);

    /// <summary>Adds the coordinates of two points.</summary>
    public static Point64 operator +(Point64 left, Point64 right) => new(left.X + right.X, left.Y + right.Y);

    /// <summary>Subtracts the coordinates of two points.</summary>
    public static Point64 operator -(Point64 left, Point64 right) => new(left.X - right.X, left.Y - right.Y);

    /// <inheritdoc/>
    public readonly bool Equals(Point64 other) => this == other;

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is Point64 other && this == other;

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(X, Y);

    /// <summary>Returns the coordinates as <c>x,y</c>, the same in every culture.</summary>
    public override readonly string ToString() => FormattableString.Invariant($"{X},{Y}");

    // a cast would turn NaN into 0; a value too large for a long becomes the nearest one, which no operation accepts
    private static long Round(double value, string parameterName) => !double.IsNaN(value)
        ? (long)Math.Round(value, MidpointRounding.AwayFromZero)
        : throw new ArgumentOutOfRangeException(parameterName, value, "The coordinate isn't a number.");
}
