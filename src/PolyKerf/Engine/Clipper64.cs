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

/// <summary>Runs boolean operations on polygons with integer coordinates.</summary>
/// <remarks>Coordinates may be up to 2^61 - 1 in size. Empty paths, and closed paths with fewer than three different
/// points, are accepted and add nothing.</remarks>
public sealed class Clipper64 : ClipperBase
{
    /// <summary>Adds polygons to operate on.</summary>
    /// <param name="paths">The polygons to add. They are copied.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is too large. Nothing has been added.</exception>
    public void AddSubject(Paths64 paths) => AddSubject(paths, nameof(paths));

    internal void AddSubject(Paths64 paths, string parameterName) =>
        AddPaths(paths, PathType.Subject, false, parameterName);

    /// <summary>Adds polygons to operate with: those to intersect with, to unite with or to subtract.</summary>
    /// <param name="paths">The polygons to add. They are copied.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is too large. Nothing has been added.</exception>
    public void AddClip(Paths64 paths) => AddClip(paths, nameof(paths));

    internal void AddClip(Paths64 paths, string parameterName) => AddPaths(paths, PathType.Clip, false, parameterName);

    internal void AddOpenSubject(Paths64 paths) => AddPaths(paths, PathType.Subject, true, nameof(paths));

    /// <summary>Runs an operation. The added paths are kept, so another one can follow.</summary>
    /// <param name="clipType">Intersection, union, difference or xor.</param>
    /// <param name="fillRule">Which regions of the added paths count as filled.</param>
    /// <param name="solutionClosed">Receives the result in place of its current content. Outer polygons have a
    /// positive area and holes a negative one.</param>
    /// <returns>Whether the operation succeeded. If not, the result is empty.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The operation or the fill rule isn't one of the defined
    /// values.</exception>
    public bool Execute(ClipType clipType, FillRule fillRule, Paths64 solutionClosed) =>
        Execute(clipType, fillRule, solutionClosed, []);

    internal bool Execute(ClipType clipType, FillRule fillRule, Paths64 solutionClosed, Paths64 solutionOpen)
    {
        CheckOperation(clipType, fillRule);
        ArgumentNullException.ThrowIfNull(solutionClosed);
        solutionClosed.Clear();
        solutionOpen.Clear();

        try
        {
            if (ExecuteInternal(clipType, fillRule, false)) BuildPaths64(solutionClosed, solutionOpen);

            return _succeeded;
        }
        finally
        {
            CleanUp();
        }
    }

    internal bool Execute(ClipType clipType, FillRule fillRule, PolyTree64 polytree, Paths64 solutionOpen)
    {
        CheckOperation(clipType, fillRule);
        polytree.Clear();
        solutionOpen.Clear();

        try
        {
            if (ExecuteInternal(clipType, fillRule, true)) BuildTree(polytree, solutionOpen);

            return _succeeded;
        }
        finally
        {
            CleanUp();
        }
    }
}
