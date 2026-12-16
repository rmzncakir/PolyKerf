using System;
using System.Collections.Generic;
using System.Linq;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Polygonize;
using NetTopologySuite.Operation.Union;
using PolyKerf.Tests.Data;

namespace PolyKerf.Tests.Oracle;

/// <summary>The area of a boolean operation worked out without a sweep, to check the engine against something that shares
/// no code or method with it.</summary>
/// <remarks>NetTopologySuite cuts the plane into faces along all edges, and each face counts when the winding numbers
/// around a point inside it say so. Nothing is rounded to integers, so the engine's area differs by up to its own
/// rounding.</remarks>
internal static class FaceArea
{
    /// <returns>The filled area, and the length of the edges of the filled faces.</returns>
    public static (double Area, double Perimeter) Measure(ClipInput input)
    {
        var factory = new GeometryFactory();
        var edges = new List<NetTopologySuite.Geometries.Geometry>();

        foreach ((long X, long Y)[] path in input.Subjects.Concat(input.Clips))
        {
            for (int i = 0; i < path.Length; i++)
            {
                (long X, long Y) a = path[i], b = path[(i + 1) % path.Length];

                if (a != b) edges.Add(factory.CreateLineString([new Coordinate(a.X, a.Y), new Coordinate(b.X, b.Y)]));
            }
        }

        if (edges.Count == 0) return (0, 0);

        var polygonizer = new Polygonizer();
        polygonizer.Add(UnaryUnionOp.Union(edges));
        double area = 0, perimeter = 0;

        foreach (NetTopologySuite.Geometries.Geometry face in polygonizer.GetPolygons())
        {
            Coordinate inside = face.InteriorPoint.Coordinate;

            if (!IsFilled(input, Winding(input.Subjects, inside), Winding(input.Clips, inside))) continue;

            area += face.Area;
            perimeter += face.Length;
        }

        return (area, perimeter);
    }

    private static bool IsFilled(ClipInput input, int subject, int clip)
    {
        bool inSubject = IsFilled(input.FillRule, subject), inClip = IsFilled(input.FillRule, clip);

        return input.Operation switch
        {
            ClipType.Intersection => inSubject && inClip,
            ClipType.Union => inSubject || inClip,
            ClipType.Difference => inSubject && !inClip,
            ClipType.Xor => inSubject != inClip,
            _ => throw new ArgumentOutOfRangeException(nameof(input)),
        };
    }

    private static bool IsFilled(FillRule fillRule, int winding) => fillRule switch
    {
        FillRule.EvenOdd => winding % 2 != 0,
        FillRule.NonZero => winding != 0,
        FillRule.Positive => winding > 0,
        FillRule.Negative => winding < 0,
        _ => throw new ArgumentOutOfRangeException(nameof(fillRule)),
    };

    private static int Winding(IReadOnlyList<(long X, long Y)[]> paths, Coordinate pt)
    {
        int winding = 0;

        foreach ((long X, long Y)[] path in paths)
        {
            for (int i = 0; i < path.Length; i++)
            {
                (long X, long Y) a = path[i], b = path[(i + 1) % path.Length];

                if (a.Y <= pt.Y == b.Y <= pt.Y) continue;

                double side = (b.X - a.X) * (pt.Y - a.Y) - (pt.X - a.X) * (b.Y - a.Y);

                if (b.Y > a.Y && side > 0) winding++;
                else if (b.Y < a.Y && side < 0) winding--;
            }
        }

        return winding;
    }
}
