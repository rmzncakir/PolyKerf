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

/// <summary>An axis-aligned rectangle with integer coordinates. <c>top</c> is the smaller y.</summary>
/// <param name="left">The smallest x.</param>
/// <param name="top">The smallest y.</param>
/// <param name="right">The largest x.</param>
/// <param name="bottom">The largest y.</param>
public struct Rect64(long left, long top, long right, long bottom) : IEquatable<Rect64>
{
    /// <summary>The smallest x.</summary>
    public long left = left;

    /// <summary>The smallest y.</summary>
    public long top = top;

    /// <summary>The largest x.</summary>
    public long right = right;

    /// <summary>The largest y.</summary>
    public long bottom = bottom;

    internal static Rect64 Invalid => new(long.MaxValue, long.MaxValue, long.MinValue, long.MinValue);

    /// <summary>The horizontal extent.</summary>
    public readonly long Width => right - left;

    /// <summary>The vertical extent.</summary>
    public readonly long Height => bottom - top;

    /// <summary>Whether the rectangle has no area.</summary>
    public readonly bool IsEmpty() => bottom <= top || right <= left;

    /// <summary>The centre of the rectangle.</summary>
    public readonly Point64 MidPoint() => new((left + right) / 2, (top + bottom) / 2);

    /// <summary>Whether a point lies inside the rectangle and not on its border.</summary>
    /// <param name="pt">The point to test.</param>
    public readonly bool Contains(Point64 pt) => pt.X > left && pt.X < right && pt.Y > top && pt.Y < bottom;

    /// <summary>Whether another rectangle lies inside this one. Shared borders are allowed.</summary>
    /// <param name="rec">The rectangle to test.</param>
    public readonly bool Contains(Rect64 rec) =>
        rec.left >= left && rec.right <= right && rec.top >= top && rec.bottom <= bottom;

    /// <summary>Whether two rectangles overlap or touch.</summary>
    /// <param name="rec">The rectangle to test.</param>
    public readonly bool Intersects(Rect64 rec) =>
        Math.Max(left, rec.left) <= Math.Min(right, rec.right) && Math.Max(top, rec.top) <= Math.Min(bottom, rec.bottom);

    /// <summary>Compares two rectangles exactly.</summary>
    public static bool operator ==(Rect64 a, Rect64 b) =>
        a.left == b.left && a.top == b.top && a.right == b.right && a.bottom == b.bottom;

    /// <summary>Compares two rectangles exactly.</summary>
    public static bool operator !=(Rect64 a, Rect64 b) => !(a == b);

    /// <inheritdoc/>
    public readonly bool Equals(Rect64 other) => this == other;

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is Rect64 other && this == other;

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(left, top, right, bottom);

    /// <summary>Returns the sides as <c>left,top,right,bottom</c>, the same in every culture.</summary>
    public override readonly string ToString() => FormattableString.Invariant($"{left},{top},{right},{bottom}");
}
