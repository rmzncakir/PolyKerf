using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NetTopologySuite.Algorithm.Construct;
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
    /// <summary>For comparing many inputs. One of them can take 70 MB for a moment, and without a limit a long run keeps
    /// adding threads. More than these few don't make it faster.</summary>
    public static ParallelOptions Workers { get; } = new() { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) };

    /// <returns>The filled area, and the length of the edges of the filled faces.</returns>
    public static (double Area, double Perimeter) Measure(ClipInput input)
    {
        double area = 0, perimeter = 0;

        foreach (NetTopologySuite.Geometries.Geometry face in Faces(input))
        {
            if (!IsFilled(input, face.InteriorPoint.Coordinate)) continue;

            area += face.Area;
            perimeter += face.Length;
        }

        return (area, perimeter);
    }

    /// <summary>Compares a result with the input face by face.</summary>
    /// <param name="input">The operation.</param>
    /// <param name="solution">Its result, with outers wound counter-clockwise.</param>
    /// <param name="minRadius">Faces that no circle of this radius fits in aren't judged. The engine's rounding can close
    /// or move them.</param>
    /// <returns>The area of the faces that should be filled and aren't, that of those that are filled and shouldn't be, and
    /// the number of faces compared.</returns>
    public static (double Missing, double Extra, int Faces) Compare(ClipInput input, IReadOnlyList<(long X, long Y)[]> solution,
        double minRadius)
    {
        double missing = 0, extra = 0;
        int faces = 0;

        foreach (NetTopologySuite.Geometries.Geometry face in Faces(input))
        {
            faces++;
            Coordinate inside = face.InteriorPoint.Coordinate;

            if (IsFilled(input, inside) == (Winding(solution, inside) != 0)) continue;

            // this may be beside an edge that rounding moved, so the middle of the face decides
            LineString radius = MaximumInscribedCircle.GetRadiusLine(face, minRadius / 4);
            inside = radius.Coordinates[0];
            bool shouldBeFilled = IsFilled(input, inside);

            if (radius.Length < minRadius || shouldBeFilled == (Winding(solution, inside) != 0)) continue;
            if (shouldBeFilled) missing += face.Area;
            else extra += face.Area;
        }

        return (missing, extra, faces);
    }

    private static ICollection<NetTopologySuite.Geometries.Geometry> Faces(ClipInput input)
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

        if (edges.Count == 0) return [];

        var polygonizer = new Polygonizer();
        polygonizer.Add(UnaryUnionOp.Union(edges));
        return polygonizer.GetPolygons();
    }

    private static bool IsFilled(ClipInput input, Coordinate pt)
    {
        bool inSubject = IsFilled(input.FillRule, Winding(input.Subjects, pt));
        bool inClip = IsFilled(input.FillRule, Winding(input.Clips, pt));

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
