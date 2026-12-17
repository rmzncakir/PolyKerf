/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.minkowski.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)         *
*******************************************************************************/

using System;

namespace PolyKerf;

/// <summary>Minkowski sums and differences: what a pattern's outline covers on its way along a path.</summary>
/// <remarks>
/// <para>Only the outlines count, not the areas inside them. Where a closed path goes around more than the pattern can
/// cover, the result has a hole.</para>
/// <para>In the results outer polygons have a positive area and holes a negative one. The direction of the pattern and the
/// path doesn't matter. An empty pattern or path gives an empty result, and so does a single point in place of
/// either.</para>
/// </remarks>
public static class Minkowski
{
    /// <summary>Returns the sums of every point on the path's outline and every point on the pattern's.</summary>
    /// <param name="pattern">A closed path.</param>
    /// <param name="path">The path that the pattern follows.</param>
    /// <param name="isClosed">Whether the path's last point is joined to its first.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate, or a sum, is too large.</exception>
    /// <exception cref="ClippingException">The operation failed.</exception>
    public static Paths64 Sum(Path64 pattern, Path64 path, bool isClosed) => Combine(pattern, path, true, isClosed);

    /// <summary>Returns the sums of every point on the path's outline and every point on the pattern's.</summary>
    /// <param name="pattern">A closed path.</param>
    /// <param name="path">The path that the pattern follows.</param>
    /// <param name="isClosed">Whether the path's last point is joined to its first.</param>
    /// <param name="decimalPlaces">The number of decimals to keep, from -8 to 8.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate, or a sum, isn't a number or is too large, or the number
    /// of decimals isn't from -8 to 8.</exception>
    /// <exception cref="ClippingException">The operation failed.</exception>
    public static PathsD Sum(PathD pattern, PathD path, bool isClosed, int decimalPlaces = 2) =>
        Combine(pattern, path, true, isClosed, decimalPlaces);

    /// <summary>Returns the differences between every point on the path's outline and every point on the pattern's: every
    /// offset that makes the pattern's outline, once moved by it, touch the path's.</summary>
    /// <param name="pattern">A closed path.</param>
    /// <param name="path">The path that the pattern is subtracted from.</param>
    /// <param name="isClosed">Whether the path's last point is joined to its first.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate, or a difference, is too large.</exception>
    /// <exception cref="ClippingException">The operation failed.</exception>
    public static Paths64 Diff(Path64 pattern, Path64 path, bool isClosed) => Combine(pattern, path, false, isClosed);

    /// <summary>Returns the differences between every point on the path's outline and every point on the pattern's: every
    /// offset that makes the pattern's outline, once moved by it, touch the path's.</summary>
    /// <param name="pattern">A closed path.</param>
    /// <param name="path">The path that the pattern is subtracted from.</param>
    /// <param name="isClosed">Whether the path's last point is joined to its first.</param>
    /// <param name="decimalPlaces">The number of decimals to keep, from -8 to 8.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate, or a difference, isn't a number or is too large, or the
    /// number of decimals isn't from -8 to 8.</exception>
    /// <exception cref="ClippingException">The operation failed.</exception>
    public static PathsD Diff(PathD pattern, PathD path, bool isClosed, int decimalPlaces = 2) =>
        Combine(pattern, path, false, isClosed, decimalPlaces);

    private static PathsD Combine(PathD pattern, PathD path, bool isSum, bool isClosed, int decimalPlaces)
    {
        var scale = new DecimalScale(decimalPlaces);
        return scale.ToPathsD(Combine(scale.ToPath64(pattern, nameof(pattern)), scale.ToPath64(path, nameof(path)), isSum,
            isClosed));
    }

    private static Paths64 Combine(Path64 pattern, Path64 path, bool isSum, bool isClosed)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(path);
        Geometry.CheckRange(pattern, nameof(pattern));
        Geometry.CheckRange(path, nameof(path));

        return pattern.Count == 0 || path.Count == 0
            ? []
            : Clipper.Union(Quads(pattern, path, isSum, isClosed), FillRule.NonZero);
    }

    // what each edge of the pattern covers along each edge of the path
    internal static Paths64 Quads(Path64 pattern, Path64 path, bool isSum, bool isClosed)
    {
        var placed = new Path64[path.Count];

        for (int i = 0; i < placed.Length; i++)
        {
            placed[i] = new Path64(pattern.Count);

            foreach (Point64 pt in pattern)
            {
                placed[i].Add(isSum
                    ? new Point64(path[i].X + pt.X, path[i].Y + pt.Y)
                    : new Point64(path[i].X - pt.X, path[i].Y - pt.Y));
            }

            Geometry.CheckRange(placed[i], nameof(path));
        }

        var result = new Paths64();
        Path64 from = placed[isClosed ? ^1 : 0];

        for (int i = isClosed ? 0 : 1; i < placed.Length; i++)
        {
            Path64 to = placed[i];
            int h = pattern.Count - 1;

            for (int j = 0; j < pattern.Count; j++)
            {
                Path64 quad = [from[h], to[h], to[j], from[j]];

                if (Geometry.Area(quad) < 0) quad.Reverse();

                result.Add(quad);
                h = j;
            }

            from = to;
        }

        return result;
    }
}
