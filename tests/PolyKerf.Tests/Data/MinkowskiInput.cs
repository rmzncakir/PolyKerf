using System;
using System.Globalization;
using System.Linq;

namespace PolyKerf.Tests.Data;

/// <summary>A Minkowski sum or difference as plain data.</summary>
internal sealed record MinkowskiInput((long X, long Y)[] Pattern, (long X, long Y)[] Path, bool IsSum, bool IsClosed)
{
    public override string ToString()
    {
        static string Show((long X, long Y)[] path) => string.Join(", ", path.Select(pt => new Point64(pt.X, pt.Y)));

        return string.Create(CultureInfo.InvariantCulture,
            $"sum={IsSum} closed={IsClosed}\npattern {Show(Pattern)}\npath {Show(Path)}");
    }
}
