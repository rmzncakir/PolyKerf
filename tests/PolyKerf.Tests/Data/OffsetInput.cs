using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PolyKerf.Tests.Data;

/// <summary>Paths that are added to an offset by one call.</summary>
internal sealed record OffsetPaths(IReadOnlyList<(long X, long Y)[]> Paths, JoinType JoinType, EndType EndType);

/// <summary>Everything an offset is given, in a form every engine under test can read.</summary>
internal sealed record OffsetInput(
    IReadOnlyList<OffsetPaths> Groups,
    double Delta,
    double MiterLimit = 2.0,
    double ArcTolerance = 0.0,
    bool PreserveCollinear = false,
    bool ReverseSolution = false)
{
    public override string ToString()
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"delta={Delta:R} miter={MiterLimit:R} arc={ArcTolerance:R} ");
        text.Append(CultureInfo.InvariantCulture, $"collinear={PreserveCollinear} reverse={ReverseSolution}");

        foreach (OffsetPaths group in Groups)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n{group.JoinType} {group.EndType}");

            foreach ((long X, long Y)[] path in group.Paths)
                text.Append("\n  ").AppendJoin(", ", path.Select(pt => new Point64(pt.X, pt.Y)));
        }

        return text.ToString();
    }
}
