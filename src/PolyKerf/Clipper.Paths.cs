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

// Functions that need no clipping.
public static partial class Clipper
{
    /// <summary>Returns the area a path encloses. It's positive for a path wound counter-clockwise with y pointing up, and
    /// negative for the other direction.</summary>
    /// <param name="path">A closed path. With fewer than three points the area is 0. Where a path crosses itself, parts
    /// wound the other way are subtracted.</param>
    /// <exception cref="OverflowException">The coordinates are too large, which they can only be beyond 2^61 - 1.</exception>
    public static double Area(Path64 path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Geometry.Area(path);
    }

    /// <summary>Returns the sum of the areas of paths, so that the holes of a result are subtracted.</summary>
    /// <param name="paths">Closed paths.</param>
    /// <exception cref="OverflowException">The coordinates are too large, which they can only be beyond 2^61 - 1.</exception>
    public static double Area(Paths64 paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return Geometry.Area(paths);
    }

    /// <summary>Returns the area a path encloses. It's positive for a path wound counter-clockwise with y pointing up, and
    /// negative for the other direction.</summary>
    /// <param name="path">A closed path. With fewer than three points the area is 0. Where a path crosses itself, parts
    /// wound the other way are subtracted. A coordinate that isn't a finite number gives an area that isn't one
    /// either.</param>
    public static double Area(PathD path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return Geometry.Area(path);
    }

    /// <summary>Returns the sum of the areas of paths, so that the holes of a result are subtracted.</summary>
    /// <param name="paths">Closed paths.</param>
    public static double Area(PathsD paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        double area = 0;

        foreach (PathD path in paths) area += Geometry.Area(path);

        return area;
    }

    /// <summary>Returns the smallest rectangle around a path, or an empty one at the origin for a path without
    /// points.</summary>
    public static Rect64 GetBounds(Path64 path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return path.Count == 0 ? default : Geometry.GetBounds(path);
    }

    /// <summary>Returns the smallest rectangle around all paths, or an empty one at the origin if there are no
    /// points.</summary>
    public static Rect64 GetBounds(Paths64 paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        Rect64 result = Rect64.Invalid;

        foreach (Path64 path in paths)
        {
            ArgumentNullException.ThrowIfNull(path, nameof(paths));
            Geometry.AddToBounds(ref result, path);
        }

        return result.left > result.right ? default : result;
    }

    /// <summary>Returns the smallest rectangle around a path, or an empty one at the origin for a path without
    /// points.</summary>
    /// <param name="path">The path. If a coordinate isn't a number, the sides it affects aren't numbers either.</param>
    public static RectD GetBounds(PathD path)
    {
        ArgumentNullException.ThrowIfNull(path);
        RectD result = RectD.Invalid;
        Geometry.AddToBounds(ref result, path);
        return path.Count == 0 ? default : result;
    }

    /// <summary>Returns the smallest rectangle around all paths, or an empty one at the origin if there are no
    /// points.</summary>
    /// <param name="paths">The paths. If a coordinate isn't a number, the sides it affects aren't numbers either.</param>
    public static RectD GetBounds(PathsD paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        RectD result = RectD.Invalid;

        foreach (PathD path in paths)
        {
            ArgumentNullException.ThrowIfNull(path, nameof(paths));
            Geometry.AddToBounds(ref result, path);
        }

        return result.left > result.right ? default : result;
    }

    /// <summary>Returns a moved copy of a path.</summary>
    /// <param name="path">The path to move. It isn't changed.</param>
    /// <param name="dx">How far to move it horizontally.</param>
    /// <param name="dy">How far to move it vertically.</param>
    /// <exception cref="OverflowException">A moved coordinate doesn't fit in 64 bits.</exception>
    public static Path64 TranslatePath(Path64 path, long dx, long dy)
    {
        ArgumentNullException.ThrowIfNull(path);
        var result = new Path64(path.Count);

        foreach (Point64 pt in path) result.Add(checked(new Point64(pt.X + dx, pt.Y + dy)));

        return result;
    }

    /// <summary>Returns moved copies of paths.</summary>
    /// <param name="paths">The paths to move. They aren't changed.</param>
    /// <param name="dx">How far to move them horizontally.</param>
    /// <param name="dy">How far to move them vertically.</param>
    /// <exception cref="OverflowException">A moved coordinate doesn't fit in 64 bits.</exception>
    public static Paths64 TranslatePaths(Paths64 paths, long dx, long dy)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var result = new Paths64(paths.Count);

        foreach (Path64 path in paths) result.Add(TranslatePath(path, dx, dy));

        return result;
    }

    /// <summary>Returns a moved copy of a path.</summary>
    /// <param name="path">The path to move. It isn't changed.</param>
    /// <param name="dx">How far to move it horizontally.</param>
    /// <param name="dy">How far to move it vertically.</param>
    public static PathD TranslatePath(PathD path, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(path);
        var result = new PathD(path.Count);

        foreach (PointD pt in path) result.Add(new PointD(pt.x + dx, pt.y + dy));

        return result;
    }

    /// <summary>Returns moved copies of paths.</summary>
    /// <param name="paths">The paths to move. They aren't changed.</param>
    /// <param name="dx">How far to move them horizontally.</param>
    /// <param name="dy">How far to move them vertically.</param>
    public static PathsD TranslatePaths(PathsD paths, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var result = new PathsD(paths.Count);

        foreach (PathD path in paths) result.Add(TranslatePath(path, dx, dy));

        return result;
    }

    /// <summary>Returns a copy of a path without the points that lie close to the straight line between the points kept (the
    /// Ramer-Douglas-Peucker algorithm).</summary>
    /// <param name="path">The path. It counts as open, so its first and last points are kept. A path with fewer than five
    /// points is copied as it is.</param>
    /// <param name="epsilon">How far from that line a point may lie and still be left out.</param>
    /// <remarks>Where a path returns to one of its points, the point before the repeated one is left out too, however far it
    /// lies. So leave out the last point of a closed path if it repeats the first.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The distance isn't a number or is negative, or a coordinate is too
    /// large.</exception>
    public static Path64 RamerDouglasPeucker(Path64 path, double epsilon)
    {
        ArgumentNullException.ThrowIfNull(path);
        CheckEpsilon(epsilon);
        Geometry.CheckRange(path, nameof(path));
        var result = new Path64(path.Count);
        PolyKerf.RamerDouglasPeucker.Simplify(path, epsilon, result);
        return result;
    }

    /// <summary>Returns copies of paths without the points that lie close to the straight line between the points
    /// kept.</summary>
    /// <param name="paths">The paths. See <see cref="RamerDouglasPeucker(Path64, double)"/> for how each is treated.</param>
    /// <param name="epsilon">How far from that line a point may lie and still be left out.</param>
    /// <exception cref="ArgumentOutOfRangeException">The distance isn't a number or is negative, or a coordinate is too
    /// large.</exception>
    public static Paths64 RamerDouglasPeucker(Paths64 paths, double epsilon)
    {
        ArgumentNullException.ThrowIfNull(paths);
        CheckEpsilon(epsilon);
        var result = new Paths64(paths.Count);

        foreach (Path64 path in paths) result.Add(RamerDouglasPeucker(path, epsilon));

        return result;
    }

    /// <summary>Returns a copy of a path without the points that lie close to the straight line between the points kept (the
    /// Ramer-Douglas-Peucker algorithm).</summary>
    /// <param name="path">The path. It counts as open, so its first and last points are kept. A path with fewer than five
    /// points is copied as it is.</param>
    /// <param name="epsilon">How far from that line a point may lie and still be left out.</param>
    /// <remarks>Where a path returns to one of its points, the point before the repeated one is left out too, however far it
    /// lies. So leave out the last point of a closed path if it repeats the first.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The distance isn't a number or is negative, or a coordinate isn't a finite
    /// number.</exception>
    public static PathD RamerDouglasPeucker(PathD path, double epsilon)
    {
        ArgumentNullException.ThrowIfNull(path);
        CheckEpsilon(epsilon);

        foreach (PointD pt in path)
            if (!double.IsFinite(pt.x) || !double.IsFinite(pt.y)) throw Geometry.OutOfRange(nameof(path), pt.ToString());

        var result = new PathD(path.Count);
        PolyKerf.RamerDouglasPeucker.Simplify(path, epsilon, result);
        return result;
    }

    /// <summary>Returns copies of paths without the points that lie close to the straight line between the points
    /// kept.</summary>
    /// <param name="paths">The paths. See <see cref="RamerDouglasPeucker(PathD, double)"/> for how each is treated.</param>
    /// <param name="epsilon">How far from that line a point may lie and still be left out.</param>
    /// <exception cref="ArgumentOutOfRangeException">The distance isn't a number or is negative, or a coordinate isn't a finite
    /// number.</exception>
    public static PathsD RamerDouglasPeucker(PathsD paths, double epsilon)
    {
        ArgumentNullException.ThrowIfNull(paths);
        CheckEpsilon(epsilon);
        var result = new PathsD(paths.Count);

        foreach (PathD path in paths) result.Add(RamerDouglasPeucker(path, epsilon));

        return result;
    }

    private static void CheckEpsilon(double epsilon)
    {
        // written so that NaN fails too
        if (!(epsilon >= 0))
            throw new ArgumentOutOfRangeException(nameof(epsilon), epsilon, "The distance isn't a number or is negative.");
    }
}
