// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace NetWasm.Compiler.Core;

/// <summary>
/// A set of the compiled program: filled while the program is built and only read afterwards. A membership test is one
/// hash probe, where an immutable set walks a tree for each, and it enumerates its items in the order they were added.
/// A pass that changes some items copies it (<see cref="ToHashSet"/>) and makes a new set of the copy.
/// </summary>
[CollectionBuilder(typeof(ProgramCollections), nameof(ProgramCollections.SetOf))]
public sealed class ProgramSet<T> : IReadOnlySet<T>
{
    private readonly HashSet<T> _items;

    internal ProgramSet(HashSet<T> items) => _items = items;

    internal static ProgramSet<T> Empty { get; } = new([]);

    public int Count => _items.Count;

    public IEqualityComparer<T> Comparer => _items.Comparer;

    public bool Contains(T item) => _items.Contains(item);

    // A changeable copy, compared as this set is.
    public HashSet<T> ToHashSet() => new(_items, _items.Comparer);

    public bool IsProperSubsetOf(IEnumerable<T> other) => _items.IsProperSubsetOf(other);

    public bool IsProperSupersetOf(IEnumerable<T> other) => _items.IsProperSupersetOf(other);

    public bool IsSubsetOf(IEnumerable<T> other) => _items.IsSubsetOf(other);

    public bool IsSupersetOf(IEnumerable<T> other) => _items.IsSupersetOf(other);

    public bool Overlaps(IEnumerable<T> other) => _items.Overlaps(other);

    public bool SetEquals(IEnumerable<T> other) => _items.SetEquals(other);

    public HashSet<T>.Enumerator GetEnumerator() => _items.GetEnumerator();

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => _items.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}
