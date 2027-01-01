// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

// A group without a filter is the IDs of the types it catches. One with a filter has three numbers for each clause: whether it filters, and the
// filter's number or the type it catches.
internal sealed class ExceptionClauseTableEncoder(IStructuredExceptionGroupKeyFactory keys) : IExceptionClauseTableEncoder
{
    private const uint HasFilters = 0x80000000u;

    private readonly IStructuredExceptionGroupKeyFactory _keys = keys ?? throw new ArgumentNullException(nameof(keys));

    public ExceptionClauseTable Encode(StructuredMethod method, StructuredExceptionGroup group, IReadOnlyDictionary<ExceptionClauseKey, int> filters, ITypeLayoutProvider types)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(filters);
        ArgumentNullException.ThrowIfNull(types);
        if (!group.Clauses.Any(static clause => clause.Kind == CilExceptionRegionKind.Filter))
        {
            ImmutableArray<int> caught = [.. group.Clauses.Where(static clause => clause.Kind == CilExceptionRegionKind.Catch).Select(clause => Caught(clause, types))];
            return new(caught, caught.Length, HasFilters: false);
        }

        var key = _keys.Create(method, group.Id);
        return new([.. group.Clauses.SelectMany((clause, index) => clause.Kind switch
        {
            CilExceptionRegionKind.Catch => new[] { 0, Caught(clause, types), 0 },
            CilExceptionRegionKind.Filter => [1, filters[new(key, index)], 0],
            _ => throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.UnsupportedCil, "a filtered exception group may contain only filters and catches", method.Header.Method.Name)),
        })], unchecked((int)(HasFilters | (uint)group.Clauses.Length)), HasFilters: true);
    }

    private static int Caught(StructuredExceptionClause clause, ITypeLayoutProvider types) => (clause.CatchTypeIdentity is { } identity
        ? types.GetObjectLayout(identity)
        : types.GetObjectLayout(clause.CatchType!.Value)).TypeId.Value;
}
