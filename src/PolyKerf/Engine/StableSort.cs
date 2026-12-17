using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PolyKerf;

/// <summary>Says whether one item sorts before another.</summary>
internal interface ILess<T>
{
    bool Less(in T a, in T b);
}

/// <summary>A merge sort that keeps equal items in their order. The sweep's result depends on that, and the sorts in
/// .NET that work in place don't promise it.</summary>
internal static class StableSort
{
    private const int RunLength = 16;

    public static void Sort<T, TLess>(List<T> list, TLess order) where TLess : struct, ILess<T>
    {
        T[] buffer = [];
        Sort(CollectionsMarshal.AsSpan(list), order, ref buffer);
    }

    /// <param name="list">The items to sort.</param>
    /// <param name="order">Says whether one item sorts before another.</param>
    /// <param name="buffer">Room for the merges. It's made larger when needed, so that repeated sorts can share it.</param>
    public static void Sort<T, TLess>(List<T> list, TLess order, ref T[] buffer) where TLess : struct, ILess<T> =>
        Sort(CollectionsMarshal.AsSpan(list), order, ref buffer);

    public static void Sort<T, TLess>(Span<T> items, TLess order) where TLess : struct, ILess<T>
    {
        T[] buffer = [];
        Sort(items, order, ref buffer);
    }

    private static void Sort<T, TLess>(Span<T> items, TLess order, ref T[] buffer) where TLess : struct, ILess<T>
    {
        for (int start = 0; start < items.Length; start += RunLength)
            InsertionSort(items.Slice(start, Math.Min(RunLength, items.Length - start)), order);

        if (items.Length <= RunLength) return;

        if (buffer.Length < items.Length) buffer = new T[Math.Max(items.Length, 2 * buffer.Length)];

        for (long width = RunLength; width < items.Length; width *= 2)
        {
            for (long start = 0; start + width < items.Length; start += 2 * width)
            {
                int length = (int)Math.Min(2 * width, items.Length - start);
                Merge(items.Slice((int)start, length), (int)width, buffer, order);
            }
        }
    }

    private static void InsertionSort<T, TLess>(Span<T> items, TLess order) where TLess : struct, ILess<T>
    {
        for (int i = 1; i < items.Length; i++)
        {
            T item = items[i];
            int j = i;

            for (; j > 0 && order.Less(item, items[j - 1]); j--) items[j] = items[j - 1];

            items[j] = item;
        }
    }

    private static void Merge<T, TLess>(Span<T> items, int mid, T[] buffer, TLess order) where TLess : struct, ILess<T>
    {
        if (!order.Less(items[mid], items[mid - 1])) return; // already in order

        Span<T> left = buffer.AsSpan(0, mid);
        items[..mid].CopyTo(left);
        int l = 0, r = mid, k = 0;

        while (l < left.Length && r < items.Length) items[k++] = order.Less(items[r], left[l]) ? items[r++] : left[l++];

        left[l..].CopyTo(items[k..]);
    }
}
