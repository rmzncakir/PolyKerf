using System;

namespace PolyKerf;

/// <summary>A heap of scanline heights that gives back the largest first.</summary>
internal sealed class ScanlineHeap
{
    private long[] _items = new long[16];

    public int Count { get; private set; }

    public long Top => _items[0];

    public void Clear() => Count = 0;

    public void Push(long y)
    {
        if (Count == _items.Length) Array.Resize(ref _items, 2 * Count);

        int i = Count++;

        while (i > 0)
        {
            int parent = (i - 1) / 2;

            if (_items[parent] >= y) break;

            _items[i] = _items[parent];
            i = parent;
        }

        _items[i] = y;
    }

    public void Pop()
    {
        long last = _items[--Count];
        int i = 0;

        while (true)
        {
            int child = 2 * i + 1;

            if (child >= Count) break;
            if (child + 1 < Count && _items[child + 1] > _items[child]) child++;
            if (_items[child] <= last) break;

            _items[i] = _items[child];
            i = child;
        }

        _items[i] = last;
    }
}
