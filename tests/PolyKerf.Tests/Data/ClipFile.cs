using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PolyKerf.Tests.Data;

/// <summary>Reads Clipper2's text test files. Unlike the original reader it rejects a line it doesn't know.</summary>
internal static class ClipFile
{
    public static IReadOnlyList<ClipCase> Load(string fileName) =>
        Parse(File.ReadLines(Path.Combine(AppContext.BaseDirectory, "data", fileName)));

    public static IReadOnlyList<ClipCase> Parse(IEnumerable<string> lines)
    {
        var cases = new List<ClipCase>();
        ClipCase? current = null;
        List<(long X, long Y)[]>? section = null;
        int lineNumber = 0;

        foreach (string raw in lines)
        {
            lineNumber++;
            string line = raw.Trim();

            if (line.Length == 0) continue;

            if (line.StartsWith("CAPTION:", StringComparison.Ordinal))
            {
                if (current is not null) cases.Add(current);

                current = new ClipCase(cases.Count + 1, "", "", 0, 0,
                    new List<(long X, long Y)[]>(), new List<(long X, long Y)[]>(), new List<(long X, long Y)[]>());
                section = null;
                continue;
            }

            if (current is null) throw Unknown(lineNumber, line);

            if (line[0] == '-' || char.IsAsciiDigit(line[0]))
            {
                if (section is null) throw Unknown(lineNumber, line);

                section.Add(ParsePath(line, lineNumber));
                continue;
            }

            section = line switch
            {
                "SUBJECTS" => (List<(long X, long Y)[]>)current.Subjects,
                "SUBJECTS_OPEN" => (List<(long X, long Y)[]>)current.OpenSubjects,
                "CLIPS" => (List<(long X, long Y)[]>)current.Clips,
                _ => null,
            };

            if (section is not null) continue;

            int colon = line.IndexOf(':', StringComparison.Ordinal);
            string value = colon < 0 ? "" : line[(colon + 1)..].Trim();
            current = (colon < 0 ? "" : line[..colon]) switch
            {
                "CLIPTYPE" => current with { Operation = value },
                "FILLRULE" => current with { FillRule = value },
                "SOL_AREA" => current with { ExpectedArea = ParseNumber(value, lineNumber) },
                "SOL_COUNT" => current with { ExpectedCount = ParseNumber(value, lineNumber) },
                _ => throw Unknown(lineNumber, line),
            };
        }

        if (current is not null) cases.Add(current);

        return cases;
    }

    private static (long X, long Y)[] ParsePath(string line, int lineNumber)
    {
        // a few upstream lines separate the pairs with a space alone
        string[] parts = line.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length % 2 != 0) throw new FormatException($"Line {lineNumber}: odd number of coordinates.");

        var path = new (long X, long Y)[parts.Length / 2];

        for (int i = 0; i < path.Length; i++)
            path[i] = (ParseNumber(parts[2 * i], lineNumber), ParseNumber(parts[2 * i + 1], lineNumber));

        return path;
    }

    private static long ParseNumber(string text, int lineNumber) =>
        long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value)
            ? value
            : throw Unknown(lineNumber, text);

    private static FormatException Unknown(int lineNumber, string text) =>
        new($"Line {lineNumber}: can't read '{(text.Length > 60 ? text[..60] : text)}'.");
}
