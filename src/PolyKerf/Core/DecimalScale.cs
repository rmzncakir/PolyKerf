using System;

namespace PolyKerf;

/// <summary>Converts between floating point coordinates and the engine's integers, keeping a fixed number of decimals.</summary>
/// <remarks>Dividing by a whole power of ten, rather than multiplying by its inverse, gives back every input that has
/// no more than the kept decimals, while the scaled value stays below 2^51.</remarks>
internal readonly struct DecimalScale
{
    public const int MaxDecimals = 8;

    private static ReadOnlySpan<double> PowersOf10 => [1, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8];

    private readonly double _power;
    private readonly bool _shrinks;

    public DecimalScale(int decimals)
    {
        if (decimals is < -MaxDecimals or > MaxDecimals)
        {
            throw new ArgumentOutOfRangeException(nameof(decimals), decimals,
                $"The number of decimals must be from -{MaxDecimals} to {MaxDecimals}.");
        }

        _power = PowersOf10[Math.Abs(decimals)];
        _shrinks = decimals < 0;
    }

    public double Scale(double value) => _shrinks ? value / _power : value * _power;

    public double Unscale(double value) => _shrinks ? value * _power : value / _power;

    public PointD Unscale(Point64 pt) => new(Unscale(pt.X), Unscale(pt.Y));

    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number or is too large.</exception>
    public Paths64 ToPaths64(PathsD paths, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(paths, parameterName);
        var result = new Paths64(paths.Count);

        foreach (PathD path in paths) result.Add(ToPath64(path, parameterName));

        return result;
    }

    /// <exception cref="ArgumentOutOfRangeException">A coordinate isn't a number or is too large.</exception>
    public Path64 ToPath64(PathD path, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(path, parameterName);
        var result = new Path64(path.Count);

        foreach (PointD pt in path)
        {
            double x = Scale(pt.x);
            double y = Scale(pt.y);

            // written so that NaN fails too
            if (!(Math.Abs(x) <= Geometry.MaxCoord && Math.Abs(y) <= Geometry.MaxCoord))
                throw Geometry.OutOfRange(parameterName, pt.ToString());

            result.Add(new Point64(x, y));
        }

        return result;
    }

    public PathsD ToPathsD(Paths64 paths)
    {
        var result = new PathsD(paths.Count);

        foreach (Path64 path in paths) result.Add(ToPathD(path));

        return result;
    }

    public PathD ToPathD(Path64 path)
    {
        var result = new PathD(path.Count);

        foreach (Point64 pt in path) result.Add(Unscale(pt));

        return result;
    }
}
