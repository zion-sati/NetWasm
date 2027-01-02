// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// A clause of an exception group, by its place in the group.
internal readonly record struct ExceptionClauseKey(StructuredExceptionGroupKey Group, int Index);

// The module's filter functions, and the number of the one each filter clause calls.
internal sealed record FilterFuncletPlan(
    ImmutableArray<FilterFunclet> Funclets,
    IReadOnlyDictionary<ExceptionClauseKey, int> Ids)
{
    // By the names a later compile finds the filters by.
    public ImmutableDictionary<string, int> Numbers { get; init; } = ImmutableDictionary<string, int>.Empty;
}
