/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2025                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.offset.cpp, Clipper2 C++ 3.0 (commit 7f9b3ac6)          *
*******************************************************************************/

using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <summary>Grows or shrinks polygons, and widens lines.</summary>
/// <remarks>
/// <para>The paths added by one call form a group. Outer polygons may be wound either way, but all the same way within a
/// group, with its holes the other way.</para>
/// <para>Arcs are worked out with the operating system's trigonometric functions. On another machine, or another version of
/// .NET, a point of an arc may come out a last unit away.</para>
/// </remarks>
public sealed partial class ClipperOffset
{
    private const double FloatingPointTolerance = 1e-12;

    // Arcs are approximated by short straight edges. Shorter ones follow the arc more closely but cost more, and very
    // short ones gain nothing because of the rounding to integers. The right number depends on the use, so the caller
    // can set an arc tolerance. Without one it's the offset distance times this, which generally gives smooth arcs
    // without very short edges. See also https://github.com/PolyClipping/Clipper2/wiki/Trigonometry
    private const double ArcConst = 0.002; // <-- 1/500

    // At this many steps for a full circle an arc is within half a unit of the true one, for offsets up to 10^11.
    private const double MaxStepsPer360 = 1 << 20;

    private readonly List<OffsetGroup> _groups = [];
    private readonly List<PointD> _norms = [];
    private Path64 _pathOut = [];
    private Paths64 _solution = [];
    private JoinType _joinType;
    private double _delta;
    private double _groupDelta;
    private double _tempLim;
    private double _stepsPerRad;
    private double _stepSin;
    private double _stepCos;
    private double _miterLimit;
    private double _arcTolerance;

    /// <summary>Creates an object without paths.</summary>
    /// <param name="miterLimit">See <see cref="MiterLimit"/>.</param>
    /// <param name="arcTolerance">See <see cref="ArcTolerance"/>.</param>
    /// <param name="preserveCollinear">See <see cref="PreserveCollinear"/>.</param>
    /// <param name="reverseSolution">See <see cref="ReverseSolution"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">The miter limit or the arc tolerance isn't a number.</exception>
    public ClipperOffset(double miterLimit = 2.0, double arcTolerance = 0.0, bool preserveCollinear = false,
        bool reverseSolution = false)
    {
        _miterLimit = CheckNumber(miterLimit, nameof(miterLimit));
        _arcTolerance = CheckNumber(arcTolerance, nameof(arcTolerance));
        PreserveCollinear = preserveCollinear;
        ReverseSolution = reverseSolution;
    }

    /// <summary>How far a <see cref="JoinType.Miter"/> corner may reach from the original one, as a multiple of the offset
    /// distance. Sharper corners are cut off, and with a value of 1 or less all but nearly straight ones are. A right
    /// angle needs a value above the square root of 2.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value isn't a number.</exception>
    public double MiterLimit
    {
        get => _miterLimit;
        set => _miterLimit = CheckNumber(value, nameof(value));
    }

    /// <summary>How far the edges of an arc may lie from the true arc. With 0 or less it's 1/500 of the offset
    /// distance.</summary>
    /// <remarks>A full circle gets at most 2^20 edges, however small the tolerance is.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value isn't a number.</exception>
    public double ArcTolerance
    {
        get => _arcTolerance;
        set => _arcTolerance = CheckNumber(value, nameof(value));
    }

    /// <summary>Whether the result keeps vertices that lie on the straight line between their neighbours.</summary>
    public bool PreserveCollinear { get; set; }

    /// <summary>Whether outer polygons of the result get a negative area and holes a positive one.</summary>
    public bool ReverseSolution { get; set; }

    /// <summary>Adds a path as a group of its own.</summary>
    /// <param name="path">The path. It is copied.</param>
    /// <param name="joinType">The shape of its corners. A path of a single point becomes a circle with
    /// <see cref="JoinType.Round"/> and a square with the others.</param>
    /// <param name="endType">Whether it's closed, and if not, the shape of its ends.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is too large, or a type isn't one of the defined
    /// values. Nothing has been added.</exception>
    public void AddPath(Path64 path, JoinType joinType, EndType endType)
    {
        ArgumentNullException.ThrowIfNull(path);
        AddGroup([path], joinType, endType, nameof(path));
    }

    /// <summary>Adds paths as one group.</summary>
    /// <param name="paths">The paths. They are copied.</param>
    /// <param name="joinType">The shape of their corners. A path of a single point becomes a circle with
    /// <see cref="JoinType.Round"/> and a square with the others.</param>
    /// <param name="endType">Whether they are closed, and if not, the shape of their ends.</param>
    /// <exception cref="ArgumentOutOfRangeException">A coordinate is too large, or a type isn't one of the defined
    /// values. Nothing has been added.</exception>
    public void AddPaths(Paths64 paths, JoinType joinType, EndType endType)
    {
        ArgumentNullException.ThrowIfNull(paths);
        AddGroup(paths, joinType, endType, nameof(paths));
    }

    /// <summary>Removes all paths, so that the object can be used for another offset.</summary>
    public void Clear()
    {
        _groups.Clear();
        _norms.Clear();
    }

    /// <summary>Offsets the added paths. They are kept, so another offset can follow.</summary>
    /// <param name="delta">The offset distance. Polygons grow when it's positive and shrink when it's negative. Lines get
    /// twice this width, whatever its sign. A distance under 0.5 only merges the polygons, and leaves nothing of
    /// lines.</param>
    /// <param name="solution">Receives the result in place of its current content. Outer polygons have a positive area and
    /// holes a negative one.</param>
    /// <exception cref="ArgumentOutOfRangeException">The distance isn't a number, or takes the result beyond the largest
    /// coordinate, 2^61 - 1. The solution is left as it was.</exception>
    /// <exception cref="ClippingException">The operation failed.</exception>
    public void Execute(double delta, Paths64 solution)
    {
        ArgumentNullException.ThrowIfNull(solution);

        // clean up self-intersections ...
        var clipper = new Clipper64 { PreserveCollinear = PreserveCollinear, ReverseSolution = ReverseSolution };
        clipper.AddSubject(GetRawPaths(delta));

        // outers are wound positively, whatever the orientation of the input
        if (!clipper.Execute(ClipType.Union, FillRule.Positive, solution)) throw new ClippingException();
    }

    /// <summary>Returns the offset paths before their positive union is made.</summary>
    internal Paths64 GetRawPaths(double delta)
    {
        if (!(Math.Abs(delta) < Geometry.MaxCoord)) throw DeltaOutOfRange(delta);

        _solution = [];
        ExecuteInternal(delta);
        Paths64 raw = _solution;
        _solution = [];

        foreach (Path64 path in raw)
        {
            foreach (Point64 pt in path)
            {
                if (pt.X is < -Geometry.MaxCoord or > Geometry.MaxCoord || pt.Y is < -Geometry.MaxCoord or > Geometry.MaxCoord)
                    throw DeltaOutOfRange(delta);
            }
        }

        return raw;
    }

    private static double CheckNumber(double value, string parameterName) =>
        !double.IsNaN(value) ? value : throw new ArgumentOutOfRangeException(parameterName, value, "The value isn't a number.");

    private static ArgumentOutOfRangeException DeltaOutOfRange(double delta) => new(nameof(delta), delta,
        "The offset distance isn't a number, or takes the result beyond the largest coordinate.");

    private void AddGroup(Paths64 paths, JoinType joinType, EndType endType, string parameterName)
    {
        if ((uint)joinType > (uint)JoinType.Miter)
            throw new ArgumentOutOfRangeException(nameof(joinType), joinType,
                "The join type isn't one of the defined values.");

        if ((uint)endType > (uint)EndType.Round)
            throw new ArgumentOutOfRangeException(nameof(endType), endType,
                "The end type isn't one of the defined values.");

        if (paths.Count > 0) _groups.Add(new OffsetGroup(paths, joinType, endType, parameterName));
    }

    private void ExecuteInternal(double delta)
    {
        SetGroupOrientations();

        if (Math.Abs(delta) < 0.5) // ie: offset is insignificant
        {
            foreach (OffsetGroup group in _groups)
            {
                // an open path is only as wide as its delta, so an insignificant delta leaves nothing
                if (group.EndType != EndType.Polygon) continue;

                for (int i = 0; i < group.PathsIn.Count; i++)
                {
                    if (group.IsStray(i)) continue;

                    var path = new Path64(group.PathsIn[i]);

                    if (group.IsReversed) path.Reverse();

                    _solution.Add(path);
                }
            }

            return;
        }

        _tempLim = _miterLimit <= 1 ? 2.0 : 2.0 / (_miterLimit * _miterLimit);
        _delta = delta;

        foreach (OffsetGroup group in _groups) DoGroupOffset(group);
    }

    private void DoGroupOffset(OffsetGroup group)
    {
        if (group.EndType == EndType.Polygon)
        {
            // a straight path (2 points) can now also be 'polygon' offset
            // where the ends will be treated as (180 deg.) joins
            double delta = group.OuterSign != 0 ? _delta : Math.Abs(_delta);
            _groupDelta = group.IsReversed ? -delta : delta;
        }
        else
        {
            _groupDelta = Math.Abs(_delta);
        }

        _joinType = group.JoinType;

        if (group.JoinType == JoinType.Round || group.EndType == EndType.Round) SetArcSteps(_groupDelta);

        for (int i = 0; i < group.PathsIn.Count; i++)
        {
            if (group.IsStray(i)) continue;

            Path64 path = group.PathsIn[i];
            _pathOut = [];

            if (path.Count == 1)
            {
                OffsetSinglePoint(group, path[0]);
                continue;
            }

            BuildNormals(path);
            EndType endType = group.EndType;

            if (path.Count == 2 && endType == EndType.Joined)
                endType = group.JoinType == JoinType.Round ? EndType.Round : EndType.Square;

            if (endType == EndType.Polygon)
            {
                // a path without area can only grow, so a negative delta erodes it to nothing
                if (_delta < 0 && IsFlat(path)) continue;

                OffsetPolygon(group, path);
            }
            else if (endType == EndType.Joined)
            {
                OffsetOpenJoined(group, path);
            }
            else
            {
                OffsetOpenPath(group, path, endType);
            }
        }
    }

    private void SetArcSteps(double delta)
    {
        // calculate the number of steps required to approximate a circle
        // (see https://github.com/PolyClipping/Clipper2/wiki/Trigonometry)
        // when ArcTolerance is undefined (0) then curve imprecision will be relative to the size of
        // the offset (delta). Obviously very large offsets will almost always require much less precision.
        double absDelta = Math.Abs(delta);
        double arcTol = _arcTolerance > FloatingPointTolerance ? Math.Min(absDelta, _arcTolerance) : absDelta * ArcConst;
        double stepsPer360 = Math.Min(Math.PI / Math.Acos(1 - arcTol / absDelta), absDelta * Math.PI);
        stepsPer360 = Math.Min(stepsPer360, MaxStepsPer360);
        _stepSin = Math.Sin(2 * Math.PI / stepsPer360);
        _stepCos = Math.Cos(2 * Math.PI / stepsPer360);

        if (delta < 0.0) _stepSin = -_stepSin;

        _stepsPerRad = stepsPer360 / (2 * Math.PI);
    }
}
