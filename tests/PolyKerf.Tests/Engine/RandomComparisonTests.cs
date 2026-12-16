using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using PolyKerf.Tests.Data;
using PolyKerf.Tests.Oracle;
using Xunit;

namespace PolyKerf.Tests.Engine;

public class RandomComparisonTests(ITestOutputHelper output)
{
    /// <summary>Set to compare more inputs than the short run does.</summary>
    private const string CountVariable = "POLYKERF_RANDOM_SETS";

    private const int ShortRun = 50_000;
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    public static bool IsAvailable => CppClipper.IsAvailable;

    [Fact(Skip = CppClipper.SkipReason, SkipUnless = nameof(IsAvailable))]
    public void Random_input_gives_the_same_points_as_the_original()
    {
        long count = long.TryParse(Environment.GetEnvironmentVariable(CountVariable), CultureInfo.InvariantCulture,
            out long value) ? value : ShortRun;

        long next = 0, compared = 0;
        var failures = new ConcurrentQueue<(long Number, string Difference)>();
        var workers = new Worker[Environment.ProcessorCount];

        for (int i = 0; i < workers.Length; i++)
        {
            var worker = new Worker();
            workers[i] = worker;
            worker.Thread = new Thread(() =>
            {
                while (failures.Count < 20 && Interlocked.Increment(ref next) - 1 is var number && number < count)
                {
                    worker.Started = Stopwatch.GetTimestamp();
                    worker.Number = number;

                    try
                    {
                        if (EngineComparison.FindDifference(RandomInput.Create(number)) is { } difference)
                            failures.Enqueue((number, difference));
                    }
#pragma warning disable CA1031 // whatever was thrown is reported with its input
                    catch (Exception e)
#pragma warning restore CA1031
                    {
                        failures.Enqueue((number, e.ToString()));
                    }

                    Interlocked.Increment(ref compared);
                }
            })
            { IsBackground = true };
            worker.Thread.Start();
        }

        foreach (Worker worker in workers)
        {
            while (!worker.Thread!.Join(200))
            {
                Worker? stuck = workers.FirstOrDefault(
                    w => w.Thread!.IsAlive && Stopwatch.GetElapsedTime(Volatile.Read(ref w.Started)) > TimeLimit);

                if (stuck is not null)
                    Assert.Fail($"Input {stuck.Number} takes too long.\n{RandomInput.Create(stuck.Number)}");
            }
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{compared} inputs compared with C++ as paths and as a tree, {failures.Count} differ."));

        if (failures.TryDequeue(out (long Number, string Difference) failure))
        {
            ClipInput smallest = EngineComparison.Shrink(RandomInput.Create(failure.Number));
            Assert.Fail($"Input {failure.Number} differs: {failure.Difference}\nSmallest form: {smallest}\n" +
                $"Other inputs: {string.Join(' ', failures.Select(f => f.Number))}");
        }

        Assert.Equal(count, compared);
    }

    private sealed class Worker
    {
        public Thread? Thread;
        public long Number;
        public long Started = Stopwatch.GetTimestamp();
    }
}
