// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Layout;

// Layouts by key that are only ever added: a layout once resolved is what it stays for the compile, so a fork cannot
// change or drop one it shares. The keys are kept in the order they were added, which is also the order the map
// enumerates in, so what was added since a point is read without reading the rest (ManagedLayoutForkPublisher).
internal sealed class AddedLayouts<TKey, TValue>(IEqualityComparer<TKey>? comparer = null) : IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _entries = new(comparer);
    private readonly List<TKey> _added = [];

    public IEqualityComparer<TKey> Comparer => _entries.Comparer;

    // The keys in the order they were added.
    public IReadOnlyList<TKey> Added => _added;

    public int Count => _added.Count;

    public TValue this[TKey key] => _entries[key];

    public IEnumerable<TKey> Keys => _entries.Keys;

    public IEnumerable<TValue> Values => _entries.Values;

    public void Add(TKey key, TValue value)
    {
        _entries.Add(key, value);
        _added.Add(key);
    }

    public bool TryAdd(TKey key, TValue value)
    {
        if (!_entries.TryAdd(key, value)) return false;
        _added.Add(key);
        return true;
    }

    public bool ContainsKey(TKey key) => _entries.ContainsKey(key);

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) => _entries.TryGetValue(key, out value);

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => _entries.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

// A set of layouts that is only ever added to, its items kept in the order they were added.
internal sealed class AddedLayoutSet<T> : IReadOnlyCollection<T> where T : notnull
{
    private readonly HashSet<T> _items = [];
    private readonly List<T> _added = [];

    // The items in the order they were added.
    public IReadOnlyList<T> Added => _added;

    public int Count => _added.Count;

    public bool Add(T item)
    {
        if (!_items.Add(item)) return false;
        _added.Add(item);
        return true;
    }

    public bool Contains(T item) => _items.Contains(item);

    public IEnumerator<T> GetEnumerator() => _added.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
