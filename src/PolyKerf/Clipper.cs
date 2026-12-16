/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)                   *
*******************************************************************************/

using System;

namespace PolyKerf;

/// <summary>Polygon operations as single calls.</summary>
/// <remarks>
/// <para>In the results outer polygons have a positive area and holes a negative one. Empty paths, and closed paths
/// with fewer than three different points, are accepted and add nothing.</para>
/// <para>A coordinate that isn't a number, or that exceeds 2^61 - 1 once scaled by 10 to the power of the kept
/// decimals, throws an <see cref="ArgumentOutOfRangeException"/>. An operation that fails inside the engine throws a
/// <see cref="ClippingException"/> rather than returning an empty result.</para>
/// </remarks>
public static class Clipper
{
    /// <summary>Returns the regions covered by both the subjects and the clips.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to intersect them with.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    public static Paths64 Intersect(Paths64 subject, Paths64 clip, FillRule fillRule) =>
        BooleanOp(ClipType.Intersection, subject, clip, fillRule);

    /// <summary>Returns the regions covered by both the subjects and the clips.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to intersect them with.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    /// <param name="precision">The number of decimals to keep, from -8 to 8.</param>
    public static PathsD Intersect(PathsD subject, PathsD clip, FillRule fillRule, int precision = 2) =>
        BooleanOp(ClipType.Intersection, subject, clip, fillRule, precision);

    /// <summary>Merges polygons.</summary>
    /// <param name="subject">The polygons to merge.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    public static Paths64 Union(Paths64 subject, FillRule fillRule) =>
        BooleanOp(ClipType.Union, subject, null, fillRule);

    /// <summary>Returns the regions covered by the subjects, the clips or both.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to unite them with.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    public static Paths64 Union(Paths64 subject, Paths64 clip, FillRule fillRule) =>
        BooleanOp(ClipType.Union, subject, clip, fillRule);

    /// <summary>Merges polygons, keeping two decimals.</summary>
    /// <param name="subject">The polygons to merge.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    public static PathsD Union(PathsD subject, FillRule fillRule) =>
        BooleanOp(ClipType.Union, subject, null, fillRule);

    /// <summary>Returns the regions covered by the subjects, the clips or both.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to unite them with.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    /// <param name="precision">The number of decimals to keep, from -8 to 8.</param>
    public static PathsD Union(PathsD subject, PathsD clip, FillRule fillRule, int precision = 2) =>
        BooleanOp(ClipType.Union, subject, clip, fillRule, precision);

    /// <summary>Returns the regions covered by the subjects but not by the clips.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to subtract.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    public static Paths64 Difference(Paths64 subject, Paths64 clip, FillRule fillRule) =>
        BooleanOp(ClipType.Difference, subject, clip, fillRule);

    /// <summary>Returns the regions covered by the subjects but not by the clips.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to subtract.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    /// <param name="precision">The number of decimals to keep, from -8 to 8.</param>
    public static PathsD Difference(PathsD subject, PathsD clip, FillRule fillRule, int precision = 2) =>
        BooleanOp(ClipType.Difference, subject, clip, fillRule, precision);

    /// <summary>Returns the regions covered by either the subjects or the clips, but not both.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to compare them with.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    public static Paths64 Xor(Paths64 subject, Paths64 clip, FillRule fillRule) =>
        BooleanOp(ClipType.Xor, subject, clip, fillRule);

    /// <summary>Returns the regions covered by either the subjects or the clips, but not both.</summary>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to compare them with.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    /// <param name="precision">The number of decimals to keep, from -8 to 8.</param>
    public static PathsD Xor(PathsD subject, PathsD clip, FillRule fillRule, int precision = 2) =>
        BooleanOp(ClipType.Xor, subject, clip, fillRule, precision);

    /// <summary>Runs a boolean operation.</summary>
    /// <param name="clipType">The operation.</param>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to operate with, or null for none.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is too large.</exception>
    /// <exception cref="ClippingException">The operation failed.</exception>
    public static Paths64 BooleanOp(ClipType clipType, Paths64 subject, Paths64? clip, FillRule fillRule)
    {
        var clipper = new Clipper64();
        clipper.AddSubject(subject);

        if (clip is not null) clipper.AddClip(clip);

        var solution = new Paths64();

        if (!clipper.Execute(clipType, fillRule, solution)) throw new ClippingException();

        return solution;
    }

    /// <summary>Runs a boolean operation.</summary>
    /// <param name="clipType">The operation.</param>
    /// <param name="subject">The polygons to operate on.</param>
    /// <param name="clip">The polygons to operate with, or null for none.</param>
    /// <param name="fillRule">Which regions of the paths count as filled.</param>
    /// <param name="precision">The number of decimals to keep, from -8 to 8.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number or is too large, or the number of
    /// decimals isn't from -8 to 8.</exception>
    /// <exception cref="ClippingException">The operation failed.</exception>
    public static PathsD BooleanOp(ClipType clipType, PathsD subject, PathsD? clip, FillRule fillRule,
        int precision = 2)
    {
        var clipper = new ClipperD(precision);
        clipper.AddSubject(subject);

        if (clip is not null) clipper.AddClip(clip);

        var solution = new PathsD();

        if (!clipper.Execute(clipType, fillRule, solution)) throw new ClippingException();

        return solution;
    }
}
