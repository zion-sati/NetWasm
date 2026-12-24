// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Every method's effects as known, the analyzed method's as they stand; a method of the
// program with no known effects has none.
internal sealed class KnownByRefEffects(string identity, IReadOnlySet<string> methods,
    IReadOnlyDictionary<string, ManagedByRefMethodEffects> known) : IEntryLookup<string, ManagedByRefMethodEffects>
{
    public ManagedByRefMethodEffects Own { get; set; } = ManagedByRefMethodEffects.Empty;

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out ManagedByRefMethodEffects value)
    {
        if (string.Equals(key, identity, StringComparison.Ordinal)) value = Own;
        else if (!known.TryGetValue(key, out value!) && methods.Contains(key)) value = ManagedByRefMethodEffects.Empty;
        return value is not null;
    }
}
