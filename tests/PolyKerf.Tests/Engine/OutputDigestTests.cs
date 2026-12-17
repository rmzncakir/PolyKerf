using System.Linq;
using PolyKerf.Tests.Data;
using Xunit;

namespace PolyKerf.Tests.Engine;

/// <summary>Sums up what many fixed inputs give in one number. A change that's only meant to make PolyKerf faster must
/// leave it as it is.</summary>
/// <remarks>Offsets aren't in it, since round joins use <see cref="System.Math.Sin"/>, which may differ in the last bit
/// from one machine to another. The rest only adds, multiplies, divides and rounds.</remarks>
public class OutputDigestTests
{
    [Fact]
    public void Fixed_inputs_give_the_same_output()
    {
        var digest = new Digest();

        for (long number = 0; number < 4_000; number++)
        {
            (long[] closed, long[] open) = EngineComparison.Run(RandomInput.Create(number));
            digest.Add(closed);
            digest.Add(open);
        }

        // many small convex polygons, with many crossings in one scanbeam
        for (long number = 0; number < 300; number++) digest.Add(EngineComparison.Run(PartPair.Create(number)).Closed);

        for (long number = 0; number < 1_000; number++)
        {
            MinkowskiInput input = RandomInput.CreateMinkowski(number);
            Path64 pattern = ToPath(input.Pattern), path = ToPath(input.Path);
            Paths64 solution = input.IsSum ? Minkowski.Sum(pattern, path, input.IsClosed) : Minkowski.Diff(pattern, path, input.IsClosed);

            digest.Add(solution.Count);

            foreach (Path64 result in solution) digest.Add([result.Count, .. result.SelectMany(pt => new[] { pt.X, pt.Y })]);
        }

        Assert.Equal("391FEECF3400AF31", digest.ToString());

        static Path64 ToPath((long X, long Y)[] path) => new(path.Select(pt => new Point64(pt.X, pt.Y)));
    }

    // FNV-1a, 64 bits
    private sealed class Digest
    {
        private ulong _value = 14695981039346656037;

        public void Add(long[] values)
        {
            Add(values.Length);

            foreach (long value in values) Add(value);
        }

        public void Add(long value)
        {
            for (int i = 0; i < 8; i++)
            {
                _value ^= (byte)(value >> (8 * i));
                _value *= 1099511628211;
            }
        }

        public override string ToString() => _value.ToString("X16", System.Globalization.CultureInfo.InvariantCulture);
    }
}
