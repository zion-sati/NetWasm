// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A program's dictionaries and sets with one entry added, replaced or removed, for tests that build a program and then
// change it. Each edit copies; the compiler itself copies once (ToDictionary) and changes the copy.
internal static class ProgramCollectionEdits
{
    public static ProgramDictionary<TKey, TValue> Add<TKey, TValue>(
        this ProgramDictionary<TKey, TValue> entries, TKey key, TValue value)
        where TKey : notnull
    {
        var copy = entries.ToDictionary();
        copy.Add(key, value);
        return ProgramCollections.Adopt(copy);
    }

    public static ProgramDictionary<TKey, TValue> SetItem<TKey, TValue>(
        this ProgramDictionary<TKey, TValue> entries, TKey key, TValue value)
        where TKey : notnull
    {
        var copy = entries.ToDictionary();
        copy[key] = value;
        return ProgramCollections.Adopt(copy);
    }

    public static ProgramDictionary<TKey, TValue> Remove<TKey, TValue>(
        this ProgramDictionary<TKey, TValue> entries, TKey key)
        where TKey : notnull
    {
        var copy = entries.ToDictionary();
        copy.Remove(key);
        return ProgramCollections.Adopt(copy);
    }

    public static ProgramSet<T> Add<T>(this ProgramSet<T> items, T item)
    {
        var copy = items.ToHashSet();
        copy.Add(item);
        return ProgramCollections.Adopt(copy);
    }
}
