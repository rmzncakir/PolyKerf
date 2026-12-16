using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PolyKerf.Tests.Data;

/// <summary>Everything a boolean operation is given, in a form every engine under test can read.</summary>
internal sealed record ClipInput(
    ClipType Operation,
    FillRule FillRule,
    IReadOnlyList<(long X, long Y)[]> Subjects,
    IReadOnlyList<(long X, long Y)[]> OpenSubjects,
    IReadOnlyList<(long X, long Y)[]> Clips,
    bool PreserveCollinear = true,
    bool ReverseSolution = false)
{
    public static Paths64 ToPaths64(IEnumerable<(long X, long Y)[]> paths) =>
        new(paths.Select(path => new Path64(path.Select(pt => new Point64(pt.X, pt.Y)))));

    public override string ToString()
    {
        var text = new StringBuilder();
        text.Append(System.Globalization.CultureInfo.InvariantCulture,
            $"{Operation} {FillRule} collinear={PreserveCollinear} reverse={ReverseSolution}");

        foreach ((string name, IReadOnlyList<(long X, long Y)[]> paths) in
            new[] { ("subject", Subjects), ("open", OpenSubjects), ("clip", Clips) })
        {
            foreach ((long X, long Y)[] path in paths)
                text.Append('\n').Append(name).Append(": ").AppendJoin(", ", path.Select(pt => new Point64(pt.X, pt.Y)));
        }

        return text.ToString();
    }
}
