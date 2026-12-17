using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PolyKerf.Benchmarks;

/// <summary>An offset read from a file: the settings on the first line, then groups of paths, each under a line with its
/// join and end type.</summary>
internal sealed class OffsetInput
{
    public double Delta { get; private init; }

    public double MiterLimit { get; private init; }

    public double ArcTolerance { get; private init; }

    public bool PreserveCollinear { get; private init; }

    public bool ReverseSolution { get; private init; }

    public List<(string JoinType, string EndType, List<(long X, long Y)[]> Paths)> Groups { get; } = [];

    public int PointCount
    {
        get
        {
            int count = 0;

            foreach ((_, _, List<(long X, long Y)[]> paths) in Groups)
            {
                foreach ((long X, long Y)[] path in paths) count += path.Length;
            }

            return count;
        }
    }

    public static OffsetInput Read(string fileName)
    {
        string[] lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "data", fileName));
        var settings = new Dictionary<string, string>();

        foreach (string pair in lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = pair.Split('=');
            settings[parts[0]] = parts[1];
        }

        var input = new OffsetInput
        {
            Delta = double.Parse(settings["delta"], CultureInfo.InvariantCulture),
            MiterLimit = double.Parse(settings["miter"], CultureInfo.InvariantCulture),
            ArcTolerance = double.Parse(settings["arc"], CultureInfo.InvariantCulture),
            PreserveCollinear = bool.Parse(settings["collinear"]),
            ReverseSolution = bool.Parse(settings["reverse"]),
        };

        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;

            if (!lines[i].StartsWith(' '))
            {
                string[] types = lines[i].Split(' ');
                input.Groups.Add((types[0], types[1], []));
                continue;
            }

            string[] numbers = lines[i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var path = new (long X, long Y)[numbers.Length / 2];

            for (int j = 0; j < path.Length; j++)
            {
                path[j] = (long.Parse(numbers[2 * j], CultureInfo.InvariantCulture),
                    long.Parse(numbers[(2 * j) + 1], CultureInfo.InvariantCulture));
            }

            input.Groups[^1].Paths.Add(path);
        }

        return input;
    }
}
