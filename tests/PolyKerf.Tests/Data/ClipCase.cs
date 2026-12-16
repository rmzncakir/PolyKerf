using System.Collections.Generic;

namespace PolyKerf.Tests.Data;

/// <summary>One numbered case of a Clipper2 test file. Coordinates stay plain so every engine under test gets the same input.</summary>
internal sealed record ClipCase(
    int Number,
    string Operation,
    string FillRule,
    long ExpectedArea,
    long ExpectedCount,
    IReadOnlyList<(long X, long Y)[]> Subjects,
    IReadOnlyList<(long X, long Y)[]> OpenSubjects,
    IReadOnlyList<(long X, long Y)[]> Clips);
