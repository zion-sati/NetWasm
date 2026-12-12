// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics.CodeAnalysis;

namespace System.Threading.Tasks;

// A first-in, first-out queue in a ring whose length is a power of two, which also gives up the item at either end
// when asked for it by identity. A slot an item leaves is cleared, so the queue keeps alive only what it holds.
internal sealed class RingQueue<T>
    where T : class
{
    private const int InitialCapacity = 4;

    private T?[] _items = [];
    private int _head;
    private int _count;

    internal int Count => _count;

    internal void Enqueue(T item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (_count == _items.Length)
        {
            Grow();
        }

        _items[Slot(_count)] = item;
        _count++;
    }

    internal bool TryDequeue([NotNullWhen(true)] out T? item)
    {
        if (_count == 0)
        {
            item = null;
            return false;
        }

        item = _items[_head]!;
        RemoveFirst();
        return true;
    }

    // Removes the oldest item when it is this one.
    internal bool TryRemoveFirst(T item)
    {
        if (_count == 0 || !ReferenceEquals(_items[_head], item))
        {
            return false;
        }

        RemoveFirst();
        return true;
    }

    // Removes the newest item when it is this one.
    internal bool TryRemoveLast(T item)
    {
        if (_count == 0)
        {
            return false;
        }

        var last = Slot(_count - 1);
        if (!ReferenceEquals(_items[last], item))
        {
            return false;
        }

        _items[last] = null;
        _count--;
        return true;
    }

    private void RemoveFirst()
    {
        _items[_head] = null;
        _head = Slot(1);
        _count--;
    }

    // The slot of the item this many places after the oldest.
    private int Slot(int offset) => (_head + offset) & (_items.Length - 1);

    // Doubles the ring, the oldest item first.
    private void Grow()
    {
        var grown = new T?[_items.Length == 0 ? InitialCapacity : _items.Length * 2];
        for (var offset = 0; offset < _count; offset++)
        {
            grown[offset] = _items[Slot(offset)];
        }

        _items = grown;
        _head = 0;
    }
}
