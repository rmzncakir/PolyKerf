using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using Xunit;

namespace PolyKerf.Tests.Data;

/// <summary>Compares two engines on many numbered random inputs, on all processors.</summary>
internal static class RandomRun
{
    private const int MaxFailures = 20;
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(60);

    /// <summary>Fails with the smallest form of an input the engines differ on, or when an input takes too long.</summary>
    /// <param name="output">Receives how many inputs were really compared.</param>
    /// <param name="countVariable">The environment variable that sets another number of inputs.</param>
    /// <param name="shortRun">The number of inputs without it.</param>
    /// <param name="create">Makes an input from its number.</param>
    /// <param name="findDifference">Returns null when the engines agree, and otherwise what differs.</param>
    /// <param name="smaller">Returns variants of an input with less in them.</param>
    public static void Compare<T>(ITestOutputHelper output, string countVariable, long shortRun, Func<long, T> create,
        Func<T, string?> findDifference, Func<T, IEnumerable<T>> smaller)
    {
        long count = long.TryParse(Environment.GetEnvironmentVariable(countVariable), CultureInfo.InvariantCulture,
            out long value) ? value : shortRun;
        long next = 0, compared = 0;
        var failures = new ConcurrentQueue<(long Number, string Difference)>();
        Worker[] workers = Enumerable.Range(0, Environment.ProcessorCount).Select(_ => new Worker()).ToArray();

        foreach (Worker worker in workers)
        {
            worker.Thread = new Thread(() =>
            {
                while (failures.Count < MaxFailures && Interlocked.Increment(ref next) - 1 is var number && number < count)
                {
                    worker.Number = number;
                    Volatile.Write(ref worker.Started, Stopwatch.GetTimestamp());

                    if (Try(() => findDifference(create(number))) is { } difference) failures.Enqueue((number, difference));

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

                if (stuck is not null) Assert.Fail($"Input {stuck.Number} takes too long.\n{create(stuck.Number)}");
            }
        }

        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{compared} inputs compared with C++, {failures.Count} differ."));

        if (failures.TryDequeue(out (long Number, string Difference) failure))
        {
            Assert.Fail($"Input {failure.Number} differs: {failure.Difference}\n" +
                $"Smallest form: {Try(() => Shrink(create(failure.Number), findDifference, smaller)?.ToString())}\n" +
                $"Other inputs: {string.Join(' ', failures.Select(f => f.Number))}");
        }

        Assert.Equal(count, compared);
    }

    private static T Shrink<T>(T input, Func<T, string?> findDifference, Func<T, IEnumerable<T>> smaller)
    {
        while (true)
        {
            bool found = false;

            foreach (T candidate in smaller(input))
            {
                if (Try(() => findDifference(candidate)) is null) continue;

                input = candidate;
                found = true;
                break;
            }

            if (!found) return input;
        }
    }

    // an exception that left a worker's thread would end the whole test run
    private static string? Try(Func<string?> action)
    {
        try
        {
            return action();
        }
#pragma warning disable CA1031 // whatever was thrown is reported with its input
        catch (Exception e)
#pragma warning restore CA1031
        {
            return e.ToString();
        }
    }

    private sealed class Worker
    {
        public Thread? Thread;
        public long Number;
        public long Started = Stopwatch.GetTimestamp();
    }
}
