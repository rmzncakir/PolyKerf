/*******************************************************************************
* Author    :  Angus Johnson                                                   *
* Website   :  https://www.angusj.com                                          *
* Copyright :  Angus Johnson 2010-2026                                         *
* License   :  https://www.boost.org/LICENSE_1_0.txt                           *
* Modified  :  Translated to C# and changed for PolyKerf. Based on             *
*              clipper.triangulation.cpp, Clipper2 C++ 2.0 (commit 4be46556)   *
*******************************************************************************/

using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <content>What the sweep works on. The Y axis points down, so the bottom has the larger Y.</content>
internal sealed partial class Triangulator
{
    /// <summary>Ascending and descending edges are fixed. Both have the inside on their right.</summary>
    private enum EdgeKind
    {
        Loose,
        Ascend,
        Descend,
    }

    private readonly struct LeftToRight : ILess<Edge>
    {
        public bool Less(in Edge a, in Edge b) => a.Left.Pt.X < b.Left.Pt.X;
    }

    private readonly struct BottomToTop : ILess<Corner>
    {
        public bool Less(in Corner a, in Corner b) => a.Pt.Y == b.Pt.Y ? a.Pt.X < b.Pt.X : a.Pt.Y > b.Pt.Y;
    }

    /// <summary>Ends a triangulation that can't go on. It doesn't leave the class.</summary>
    private sealed class TriangulationException(string message) : Exception(message);

    private sealed class Corner(Point64 pt)
    {
        public Point64 Pt { get; } = pt;

        public List<Edge> Edges { get; } = new(2);

        public bool IsInnerLocalMinimum { get; set; }

        public void Remove(Edge edge)
        {
            if (!Edges.Remove(edge)) throw new TriangulationException("a corner doesn't have its edge");
        }
    }

    private sealed class Triangle(Edge a, Edge b, Edge c)
    {
        public Edge[] Edges { get; } = [a, b, c];
    }

    private sealed class Edge
    {
        public required Corner Left { get; set; }

        public required Corner Right { get; set; }

        public required Corner Bottom { get; set; }

        public required Corner Top { get; set; }

        public required EdgeKind Kind { get; set; }

        public Triangle? FirstTriangle { get; set; }

        public Triangle? SecondTriangle { get; set; }

        public bool IsActive { get; set; }

        public Edge? Next { get; set; }

        public Edge? Previous { get; set; }

        public bool IsLoose => Kind == EdgeKind.Loose;

        public bool IsLeftBound => Kind == EdgeKind.Ascend;

        public bool IsRightBound => Kind == EdgeKind.Descend;

        public bool IsHorizontal => Bottom.Pt.Y == Top.Pt.Y;

        public bool IsCompleted => FirstTriangle is not null && (SecondTriangle is not null || !IsLoose);

        public Corner OtherEnd(Corner corner) => Bottom == corner ? Top : Bottom;
    }
}
