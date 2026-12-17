using System;
using Xunit;

namespace PolyKerf.Tests.Engine;

public class GeometryTests
{
    /// <summary>Most comparisons are decided in doubles. Products that are equal, or differ by little, have to come out
    /// as they do with 128-bit integers, at every size up to that of the largest longs.</summary>
    [Fact]
    public void Products_compare_as_with_wide_integers()
    {
        var random = new Random(7);
        long[] extremes = [long.MinValue, long.MinValue + 1, long.MaxValue, -(1L << 53) - 1, (1L << 53) + 1, -1, 0, 1];

        foreach (long a in extremes)
        {
            foreach (long b in extremes)
            {
                foreach (long c in extremes)
                {
                    foreach (long d in extremes) Check(a, b, c, d);
                }
            }
        }

        for (int i = 0; i < 1_000_000; i++)
        {
            long a = Next(), b = Next();

            switch (i % 4)
            {
                case 0:
                    Check(a, b, Next(), Next());
                    break;
                case 1:
                    Check(a, b, a + random.Next(-2, 3), b + random.Next(-2, 3));
                    break;
                case 2:
                    Check(a, b, b, a + random.Next(-1, 2));
                    break;
                default:
                    // the same product from other factors: pq times r against p times qr
                    long p = random.NextInt64(1L << 31), q = random.NextInt64(1L << 31), r = random.NextInt64(1L << 31);
                    Check(p * q, r, p, (q * r) + random.Next(-1, 2));
                    break;
            }
        }

        long Next()
        {
            int bits = random.Next(64);
            long value = bits == 0 ? 0 : random.NextInt64(1L << (bits - 1), bits == 63 ? long.MaxValue : 1L << bits);
            return random.Next(2) == 0 ? value : -value;
        }

        static void Check(long a, long b, long c, long d)
        {
            int expected = Math.Sign(((Int128)a * b).CompareTo((Int128)c * d));

            if (Geometry.CompareProducts(a, b, c, d) != expected)
                Assert.Fail($"{a} * {b} against {c} * {d}, not {expected}");
        }
    }
}
