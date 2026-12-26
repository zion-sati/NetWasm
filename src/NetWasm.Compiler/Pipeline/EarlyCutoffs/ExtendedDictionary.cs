// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>A dictionary with a few entries more or in place of its own: a program's has one for every method.</summary>
internal sealed class ExtendedDictionary<TKey, TValue>(
    IReadOnlyDictionary<TKey, TValue> entries,
    ImmutableDictionary<TKey, TValue> added) : IReadOnlyDictionary<TKey, TValue>
    where TKey : notnull
{
    private readonly IReadOnlyDictionary<TKey, TValue> _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ImmutableDictionary<TKey, TValue> _added = added ?? throw new ArgumentNullException(nameof(added));

    public TValue this[TKey key] => _added.TryGetValue(key, out var value) ? value : _entries[key];

    public IEnumerable<TKey> Keys => this.Select(static entry => entry.Key);

    public IEnumerable<TValue> Values => this.Select(static entry => entry.Value);

    public int Count => _entries.Count + _added.Keys.Count(key => !_entries.ContainsKey(key));

    public bool ContainsKey(TKey key) => _added.ContainsKey(key) || _entries.ContainsKey(key);

    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) =>
        _added.TryGetValue(key, out value) || _entries.TryGetValue(key, out value);

    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() =>
        _entries.Where(entry => !_added.ContainsKey(entry.Key)).Concat(_added).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
