using System;
using System.Collections.Generic;
using PolyKerf.Tests.Data;

namespace PolyKerf.Tests.Engine;

/// <summary>Makes small random inputs. The same number gives the same input on every machine.</summary>
internal sealed class RandomInput
{
    private ulong _state;

    private RandomInput(long number) => _state = (ulong)number * 0x9E3779B97F4A7C15;

    /// <summary>Goes through every operation and fill rule in turn, mostly on a 0 to 50 grid.</summary>
    public static ClipInput Create(long number)
    {
        var random = new RandomInput(number);
        var operation = (ClipType)(1 + number % 4);
        var fillRule = (FillRule)(number / 4 % 4);

        // coarse grids force shared points, overlapping edges and crossings that round onto other edges
        (long min, long max) = random.Next(20) switch
        {
            < 12 => (0L, 50L),
            < 14 => (0L, 8L),
            < 16 => (0L, 1000L),
            < 17 => (-30_000_000L, 30_000_000L),
            < 18 => (-(1L << 45), 1L << 45),
            < 19 => (Geometry.MaxCoord - 50, Geometry.MaxCoord),
            _ => (-Geometry.MaxCoord, Geometry.MaxCoord),
        };

        return new ClipInput(operation, fillRule,
            random.Paths(1 + random.Next(4), 3, 9, min, max),
            random.Paths(random.Next(6) == 0 ? 1 + random.Next(2) : 0, 2, 6, min, max),
            random.Paths(random.Next(4), 3, 9, min, max),
            PreserveCollinear: random.Next(4) != 0,
            ReverseSolution: random.Next(8) == 0);
    }

    private List<(long X, long Y)[]> Paths(int count, int minPoints, int maxPoints, long min, long max)
    {
        var paths = new List<(long X, long Y)[]>(count);

        for (int i = 0; i < count; i++)
        {
            var path = new (long X, long Y)[minPoints + Next(maxPoints - minPoints + 1)];

            for (int j = 0; j < path.Length; j++)
            {
                path[j] = (Between(min, max), Between(min, max));

                // horizontal and vertical edges have code of their own in the sweep
                if (j > 0 && Next(5) == 0) path[j].Y = path[j - 1].Y;
                else if (j > 0 && Next(8) == 0) path[j].X = path[j - 1].X;
            }

            paths.Add(path);
        }

        return paths;
    }

    private int Next(int limit) => (int)(Next() % (ulong)limit);

    private long Between(long min, long max) => min + (long)(Next() % (ulong)(max - min + 1));

    // SplitMix64
    private ulong Next()
    {
        ulong z = _state += 0x9E3779B97F4A7C15;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
}
