// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

/// <summary>What the runtime reads of an exception group: its numbers, how many clauses they are, and whether each clause says if it filters. Without a clause that catches there is nothing to read.</summary>
internal readonly record struct ExceptionClauseTable(ImmutableArray<int> Numbers, int ClauseCount, bool HasFilters);

/// <summary>Writes an exception group's clauses as the runtime reads them.</summary>
internal interface IExceptionClauseTableEncoder
{
    // Filters are the numbers of the program's filters.
    ExceptionClauseTable Encode(StructuredMethod method, StructuredExceptionGroup group, IReadOnlyDictionary<ExceptionClauseKey, int> filters, ITypeLayoutProvider types);
}
