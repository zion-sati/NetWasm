// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Core;

/// <summary>
/// A dictionary of the compiled program: filled while the program is built and only read afterwards. A lookup is one
/// hash probe, where an immutable dictionary walks a tree for each, and it enumerates its entries in the order they were
/// added. A pass that changes some entries copies it (<see cref="ToDictionary"/>) and makes a new one of the copy.
/// </summary>
public sealed class ProgramDictionary<TKey, TValue> : IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _entries;

    internal ProgramDictionary(Dictionary<TKey, TValue> entries) => _entries = entries;

    internal static ProgramDictionary<TKey, TValue> Empty { get; } = new([]);

    public int Count => _entries.Count;

    public IEqualityComparer<TKey> Comparer => _entries.Comparer;

    public Dictionary<TKey, TValue>.KeyCollection Keys => _entries.Keys;

    public Dictionary<TKey, TValue>.ValueCollection Values => _entries.Values;

    IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => _entries.Keys;

    IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => _entries.Values;

    public TValue this[TKey key] => _entries[key];

    public bool ContainsKey(TKey key) => _entries.ContainsKey(key);

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) => _entries.TryGetValue(key, out value);

    // A changeable copy, compared as this map is.
    public Dictionary<TKey, TValue> ToDictionary() => new(_entries, _entries.Comparer);

    public Dictionary<TKey, TValue>.Enumerator GetEnumerator() => _entries.GetEnumerator();

    IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() =>
        _entries.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _entries.GetEnumerator();
}
