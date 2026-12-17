// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Threading;

namespace NetWasm.Compiler.Core;

/// <summary>
/// A string a record derives once from its own parts. Unlike <see cref="Derived{TParts, TValue}"/> it does not compare
/// the parts on each read, so the record must give every instance its own holder, a copy made with <c>with</c>
/// included (a copy constructor that makes a new one). The canonical names of method, field and property instances
/// are read so often that comparing their parts took 37 s of the issue-253 three-app's Oz compile. Holders are all
/// equal, so the record's equality ignores it. Threads that race derive the same string. Equal instances are made
/// apart (one for each call that names a method, say), so a derived string is kept as the one copy of its text that
/// every holder shares: copies held nearly all of the 93 MB these names took at the issue-253 SampleApp's first
/// closure peak.
/// </summary>
internal sealed class InstanceString
{
    private static readonly ConcurrentDictionary<string, string> s_texts = new(StringComparer.Ordinal);

    private string? _value;

    internal string Get<TState>(TState state, Func<TState, string> derive)
    {
        var value = Volatile.Read(ref _value);
        if (value is not null) return value;
        value = derive(state);
        value = s_texts.GetOrAdd(value, value);
        Volatile.Write(ref _value, value);
        return value;
    }

    public override bool Equals(object? obj) => obj is InstanceString;
    public override int GetHashCode() => 0;
}
