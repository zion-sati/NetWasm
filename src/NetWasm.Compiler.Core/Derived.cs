// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Threading;

namespace NetWasm.Compiler.Core;

/// <summary>
/// A value a record derives from some of its parts, kept with the parts it came from so
/// the record derives it once. A copy made with <c>with</c> shares the holder and derives
/// the value again only when its parts differ. Holders are all equal, so the record's
/// equality ignores it. The entry is published with a volatile write and taken with a
/// volatile read; threads that race derive the same value.
/// </summary>
internal sealed class Derived<TParts, TValue>
    where TParts : IEquatable<TParts>
{
    private Entry? _entry;

    internal TValue Get(TParts parts, Func<TParts, TValue> derive) =>
        Get(parts, derive, static (value, derivation) => derivation(value));

    internal TValue Get<TState>(TParts parts, TState state, Func<TParts, TState, TValue> derive)
    {
        var entry = Volatile.Read(ref _entry);
        if (entry is not null && entry.Parts.Equals(parts))
        {
            return entry.Value;
        }
        var value = derive(parts, state);
        Volatile.Write(ref _entry, new Entry(parts, value));
        return value;
    }

    public override bool Equals(object? obj) => obj is Derived<TParts, TValue>;

    public override int GetHashCode() => 0;

    private sealed class Entry(TParts parts, TValue value)
    {
        internal TParts Parts { get; } = parts;
        internal TValue Value { get; } = value;
    }
}
