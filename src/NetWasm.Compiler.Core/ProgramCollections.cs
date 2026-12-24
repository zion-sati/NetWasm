// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Core;

/// <summary>Makes the dictionaries and sets of the compiled program.</summary>
public static class ProgramCollections
{
    public static ProgramDictionary<TKey, TValue> EmptyDictionary<TKey, TValue>()
        where TKey : notnull => ProgramDictionary<TKey, TValue>.Empty;

    public static ProgramSet<T> EmptySet<T>() => ProgramSet<T>.Empty;

    // The dictionary itself, which whoever filled it does not change again.
    public static ProgramDictionary<TKey, TValue> Adopt<TKey, TValue>(Dictionary<TKey, TValue> entries)
        where TKey : notnull => new(entries ?? throw new ArgumentNullException(nameof(entries)));

    // The hash set itself, which whoever filled it does not change again.
    public static ProgramSet<T> Adopt<T>(HashSet<T> items) => new(items ?? throw new ArgumentNullException(nameof(items)));

    // A copy of these entries, compared by the comparer given (the key type's own when none is).
    public static ProgramDictionary<TKey, TValue> DictionaryOf<TKey, TValue>(
        IEnumerable<KeyValuePair<TKey, TValue>> entries, IEqualityComparer<TKey>? comparer = null)
        where TKey : notnull =>
        new(new Dictionary<TKey, TValue>(entries ?? throw new ArgumentNullException(nameof(entries)), comparer));

    // A copy of these items, compared by the comparer given (the item type's own when none is).
    public static ProgramSet<T> SetOf<T>(IEnumerable<T> items, IEqualityComparer<T>? comparer = null) =>
        new(new HashSet<T>(items ?? throw new ArgumentNullException(nameof(items)), comparer));

    // A set of these items: what a collection expression of a program set makes.
    public static ProgramSet<T> SetOf<T>(ReadOnlySpan<T> items)
    {
        var set = new HashSet<T>(items.Length);
        foreach (var item in items) set.Add(item);
        return new(set);
    }

    // A copy of these entries, compared by the comparer given (the key type's own when none is).
    public static ProgramDictionary<TKey, TValue> ToProgramDictionary<TKey, TValue>(
        this IEnumerable<KeyValuePair<TKey, TValue>> entries, IEqualityComparer<TKey>? comparer = null)
        where TKey : notnull => DictionaryOf(entries, comparer);

    // A copy of these items, compared by the comparer given (the item type's own when none is).
    public static ProgramSet<T> ToProgramSet<T>(this IEnumerable<T> items, IEqualityComparer<T>? comparer = null) =>
        SetOf(items, comparer);
}
