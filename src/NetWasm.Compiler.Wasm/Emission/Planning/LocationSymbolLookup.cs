// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>The symbols of a traced method's locations, which the plan lists by the method's number.</summary>
internal sealed class LocationSymbolLookup(IReadOnlyDictionary<int, ImmutableArray<StackTraceLocationSymbol>> symbols)
    : IEntryLookup<TracedMethod, ImmutableArray<StackTraceLocationSymbol>>
{
    private readonly IReadOnlyDictionary<int, ImmutableArray<StackTraceLocationSymbol>> _symbols =
        symbols ?? throw new ArgumentNullException(nameof(symbols));

    public bool TryGetValue(TracedMethod key, out ImmutableArray<StackTraceLocationSymbol> value) => _symbols.TryGetValue(key.Number.Value, out value);
}
