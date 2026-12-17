/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2024                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.engine.h, Clipper2 C++ 3.0 (commit 7f9b3ac6)            *
*******************************************************************************/

using System;

namespace PolyKerf;

/// <summary>Runs boolean operations on polygons with floating point coordinates, rounded to a fixed number of
/// decimals.</summary>
/// <remarks>A coordinate that has no more than the kept decimals comes back unchanged. After scaling by
/// 10^<c>decimals</c>, coordinates may be up to 2^61 - 1 in size. Empty paths, and closed paths with fewer than three
/// different points, are accepted and add nothing.</remarks>
public sealed class ClipperD : ClipperBase
{
    private readonly DecimalScale _scale;

    /// <summary>Creates an object that keeps the given number of decimals.</summary>
    /// <param name="roundingDecimalPrecision">The number of decimals, from -8 to 8.</param>
    /// <exception cref="ArgumentOutOfRangeException">The number of decimals isn't from -8 to 8.</exception>
    public ClipperD(int roundingDecimalPrecision = 2) => _scale = new DecimalScale(roundingDecimalPrecision);

    /// <summary>Adds polygons to operate on.</summary>
    /// <param name="paths">The polygons to add. They are copied.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number or is too large. Nothing has been
    /// added.</exception>
    public void AddSubject(PathsD paths) => AddSubject(paths, nameof(paths));

    internal void AddSubject(PathsD paths, string parameterName) => Add(paths, PathType.Subject, false, parameterName);

    /// <summary>Adds polygons to operate with: those to intersect with, to unite with or to subtract.</summary>
    /// <param name="paths">The polygons to add. They are copied.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number or is too large. Nothing has been
    /// added.</exception>
    public void AddClip(PathsD paths) => AddClip(paths, nameof(paths));

    internal void AddClip(PathsD paths, string parameterName) => Add(paths, PathType.Clip, false, parameterName);

    internal void AddOpenSubject(PathsD paths) => Add(paths, PathType.Subject, true, nameof(paths));

    /// <summary>Runs an operation. The added paths are kept, so another one can follow.</summary>
    /// <param name="clipType">Intersection, union, difference or xor.</param>
    /// <param name="fillRule">Which regions of the added paths count as filled.</param>
    /// <param name="solutionClosed">Receives the result in place of its current content. Outer polygons have a
    /// positive area and holes a negative one.</param>
    /// <returns>Whether the operation succeeded. If not, the result is empty.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The operation or the fill rule isn't one of the defined
    /// values.</exception>
    public bool Execute(ClipType clipType, FillRule fillRule, PathsD solutionClosed) =>
        Execute(clipType, fillRule, solutionClosed, []);

    internal bool Execute(ClipType clipType, FillRule fillRule, PathsD solutionClosed, PathsD solutionOpen)
    {
        CheckOperation(clipType, fillRule);
        ArgumentNullException.ThrowIfNull(solutionClosed);
        solutionClosed.Clear();
        solutionOpen.Clear();
        var closed = new Paths64();
        var open = new Paths64();

        try
        {
            if (ExecuteInternal(clipType, fillRule, false)) BuildPaths64(closed, open);
        }
        finally
        {
            CleanUp();
        }

        Unscale(closed, solutionClosed);
        Unscale(open, solutionOpen);
        return _succeeded;
    }

    internal bool Execute(ClipType clipType, FillRule fillRule, PolyTreeD polytree, PathsD solutionOpen)
    {
        CheckOperation(clipType, fillRule);
        polytree.Reset(_scale);
        solutionOpen.Clear();
        var open = new Paths64();

        try
        {
            if (ExecuteInternal(clipType, fillRule, true)) BuildTree(polytree, open);
        }
        finally
        {
            CleanUp();
        }

        Unscale(open, solutionOpen);
        return _succeeded;
    }

    private void Add(PathsD paths, PathType polyType, bool isOpen, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(paths, parameterName);
        AddPaths(_scale.ToPaths64(paths, parameterName), polyType, isOpen, parameterName);
    }

    private void Unscale(Paths64 from, PathsD to)
    {
        to.EnsureCapacity(from.Count);

        foreach (Path64 path in from) to.Add(_scale.ToPathD(path));
    }
}
