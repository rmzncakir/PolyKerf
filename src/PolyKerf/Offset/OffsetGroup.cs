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

/// <summary>Paths added to an offset together, which share a join type, an end type and an orientation.</summary>
internal sealed class OffsetGroup
{
    /// <summary>A path's area, exactly: its sign, and twice its magnitude.</summary>
    public readonly record struct ExactArea(int Sign, UInt128 TwiceMagnitude);

    public OffsetGroup(Paths64 paths, JoinType joinType, EndType endType, string parameterName)
    {
        JoinType = joinType;
        EndType = endType;
        bool isJoined = endType is EndType.Polygon or EndType.Joined;

        foreach (Path64 path in paths)
        {
            // the offset's integer arithmetic can overflow beyond the coordinate range
            Geometry.CheckRange(path, parameterName);
            var copy = new Path64(path);
            Geometry.StripDuplicates(copy, isJoined);

            // the offset code assumes every path has at least one vertex
            if (copy.Count > 0) PathsIn.Add(copy);
        }

        if (endType != EndType.Polygon) return;

        // sizes compare exactly, so paths of nearly equal size rank the same however they're wound.
        // The first path wins a tie.
        UInt128 largest = 0;

        for (int i = 0; i < PathsIn.Count; i++)
        {
            ExactArea area = GetExactArea(PathsIn[i]);
            Areas.Add(area);

            if (area.TwiceMagnitude <= largest) continue;

            largest = area.TwiceMagnitude;
            OuterSign = area.Sign;
            OuterIdx = i;
        }
    }

    public JoinType JoinType { get; }

    public EndType EndType { get; }

    public Paths64 PathsIn { get; } = [];

    /// <summary>The area of each path in a polygon group.</summary>
    public List<ExactArea> Areas { get; } = [];

    /// <summary>The largest closed path.</summary>
    public int OuterIdx { get; }

    /// <summary>The sign of the largest closed path's area, 0 if there is none.</summary>
    public int OuterSign { get; }

    /// <summary>The holes no outer encloses, null if there are none.</summary>
    public bool[]? Strays { get; set; }

    public bool IsReversed { get; set; }

    public bool IsStray(int pathIdx) => Strays is not null && Strays[pathIdx];

    private static ExactArea GetExactArea(Path64 path)
    {
        // the shoelace sum may wrap around on the way, but it ends exact whenever twice the area fits
        // in 127 bits, as it does within the coordinate range unless the path winds around often
        Int128 sum = 0;
        Point64 prev = path[^1];

        foreach (Point64 pt in path)
        {
            unchecked
            {
                sum += (Int128)prev.X * pt.Y - (Int128)pt.X * prev.Y;
            }

            prev = pt;
        }

        return new ExactArea(Int128.Sign(sum), unchecked((UInt128)(sum < 0 ? -sum : sum)));
    }
}
