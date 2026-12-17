using System;
using System.Collections.Generic;

namespace PolyKerf;

/// <content>Turns the paths into points in order and segments between them.</content>
internal sealed partial class Triangulator
{
    private void ReadPaths(Paths64 paths)
    {
        var all = new List<Point64>();
        var ends = new List<int>(); // where each path ends in the list

        foreach (Path64 path in paths)
        {
            if (IsFlat(path)) continue;

            all.AddRange(path);
            ends.Add(all.Count);
        }

        Point64[] sorted = [.. all];
        var order = new int[sorted.Length];

        for (int i = 0; i < order.Length; i++) order[i] = i;

        Array.Sort(sorted, order, Comparer<Point64>.Create(static (a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y)));

        // equal points become one, so it doesn't matter in which order the sort left them
        var indices = new int[sorted.Length];
        int count = 0;

        for (int i = 0; i < sorted.Length; i++)
        {
            if (count == 0 || sorted[i] != sorted[count - 1]) sorted[count++] = sorted[i];

            indices[order[i]] = count - 1;
        }

        Array.Resize(ref sorted, count);
        _points = sorted;
        int start = 0;

        foreach (int end in ends)
        {
            for (int i = start, previous = end - 1; i < end; previous = i++)
            {
                if (indices[previous] != indices[i]) _segments.Add((indices[previous], indices[i]));
            }

            start = end;
        }
    }

    // a path whose points all lie on one line has no inside
    private static bool IsFlat(Path64 path)
    {
        int second = path.FindIndex(pt => pt != path[0]);

        return second < 0 || !path.Exists(pt => !Geometry.IsCollinear(path[0], path[second], pt));
    }
}
