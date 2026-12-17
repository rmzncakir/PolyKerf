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

/// <summary>An axis-aligned rectangle with floating point coordinates. <c>top</c> is the smaller y.</summary>
/// <param name="left">The smallest x.</param>
/// <param name="top">The smallest y.</param>
/// <param name="right">The largest x.</param>
/// <param name="bottom">The largest y.</param>
public struct RectD(double left, double top, double right, double bottom) : IEquatable<RectD>
{
    /// <summary>The smallest x.</summary>
    public double left = left;

    /// <summary>The smallest y.</summary>
    public double top = top;

    /// <summary>The largest x.</summary>
    public double right = right;

    /// <summary>The largest y.</summary>
    public double bottom = bottom;

    internal static RectD Invalid => new(double.PositiveInfinity, double.PositiveInfinity,
        double.NegativeInfinity, double.NegativeInfinity);

    /// <summary>The horizontal extent.</summary>
    public readonly double Width => right - left;

    /// <summary>The vertical extent.</summary>
    public readonly double Height => bottom - top;

    /// <summary>Whether the rectangle has no area.</summary>
    public readonly bool IsEmpty() => bottom <= top || right <= left;

    /// <summary>The centre of the rectangle.</summary>
    public readonly PointD MidPoint() => new((left + right) / 2, (top + bottom) / 2);

    /// <summary>Whether a point lies inside the rectangle and not on its border.</summary>
    /// <param name="pt">The point to test.</param>
    public readonly bool Contains(PointD pt) => pt.x > left && pt.x < right && pt.y > top && pt.y < bottom;

    /// <summary>Whether another rectangle lies inside this one. Shared borders are allowed.</summary>
    /// <param name="rec">The rectangle to test.</param>
    public readonly bool Contains(RectD rec) =>
        rec.left >= left && rec.right <= right && rec.top >= top && rec.bottom <= bottom;

    /// <summary>Whether two rectangles overlap or touch.</summary>
    /// <param name="rec">The rectangle to test.</param>
    public readonly bool Intersects(RectD rec) =>
        Math.Max(left, rec.left) <= Math.Min(right, rec.right) && Math.Max(top, rec.top) <= Math.Min(bottom, rec.bottom);

    /// <summary>Compares two rectangles exactly.</summary>
    public static bool operator ==(RectD a, RectD b) =>
        a.left == b.left && a.top == b.top && a.right == b.right && a.bottom == b.bottom;

    /// <summary>Compares two rectangles exactly.</summary>
    public static bool operator !=(RectD a, RectD b) => !(a == b);

    /// <inheritdoc/>
    public readonly bool Equals(RectD other) =>
        left.Equals(other.left) && top.Equals(other.top) && right.Equals(other.right) && bottom.Equals(other.bottom);

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is RectD other && Equals(other);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(left, top, right, bottom);

    /// <summary>Returns the sides as <c>left,top,right,bottom</c>, the same in every culture.</summary>
    public override readonly string ToString() => FormattableString.Invariant($"{left},{top},{right},{bottom}");
}
