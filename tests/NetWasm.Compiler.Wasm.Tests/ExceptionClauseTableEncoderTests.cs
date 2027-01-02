// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Planning;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ExceptionClauseTableEncoderTests
{
    private static readonly CliTypeIdentity Number = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly EntityKey Token = new(new AssemblyIdentity("Tests"), 0x02000007);
    private static readonly IReadOnlyDictionary<ExceptionClauseKey, int> NoFilters = ImmutableDictionary<ExceptionClauseKey, int>.Empty;

    // By its identity where it has one, as an instantiation does, else by its definition.
    [Fact]
    public void AGroupWithoutAFilterIsTheTypesItCatches()
    {
        var table = Encode(NoFilters, Clause(CilExceptionRegionKind.Catch) with { CatchTypeIdentity = Number, CatchType = Token }, Clause(CilExceptionRegionKind.Finally), Clause(CilExceptionRegionKind.Catch) with { CatchType = Token });

        Assert.Equal([4, 7], table.Numbers);
        Assert.Equal((2, false), (table.ClauseCount, table.HasFilters));
    }

    [Fact]
    public void AGroupThatCatchesNothingHasNoNumbers()
    {
        var table = Encode(NoFilters, Clause(CilExceptionRegionKind.Finally), Clause(CilExceptionRegionKind.Fault));

        Assert.Empty(table.Numbers);
        Assert.Equal((0, false), (table.ClauseCount, table.HasFilters));
    }

    // Its place among the clauses finds a filter's number.
    [Fact]
    public void WithAFilterEachClauseSaysWhatItIs()
    {
        var group = Group(Clause(CilExceptionRegionKind.Catch) with { CatchType = Token }, Clause(CilExceptionRegionKind.Filter), Clause(CilExceptionRegionKind.Filter));
        var method = ExceptionGroupShapes.Method([group], [group.Id]);
        var key = new StructuredExceptionGroupKeyFactory().Create(method, group.Id);

        var table = ExceptionGroupShapes.Tables().Encode(method, group, new Dictionary<ExceptionClauseKey, int> { [new(key, 1)] = 31, [new(key, 2)] = 12 }, new TypeLayouts());

        Assert.Equal([0, 7, 0, 1, 31, 0, 1, 12, 0], table.Numbers);
        Assert.Equal((unchecked((int)0x80000003), true), (table.ClauseCount, table.HasFilters));
    }

    [Fact]
    public void AFilterBesideAFinallyIsRejected()
    {
        var group = Group(Clause(CilExceptionRegionKind.Finally), Clause(CilExceptionRegionKind.Filter));

        var error = Assert.Throws<CompilerException>(() => ExceptionGroupShapes.Tables().Encode(ExceptionGroupShapes.Method([group], [group.Id]), group, NoFilters, new TypeLayouts()));

        Assert.Equal((DiagnosticCode.UnsupportedCil, "Run"), (error.Diagnostic.Code, error.Diagnostic.Method));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (encoder, group, types) = (ExceptionGroupShapes.Tables(), Group(), new TypeLayouts());
        var method = ExceptionGroupShapes.Method([group], [group.Id]);

        Assert.Throws<ArgumentNullException>("keys", () => new ExceptionClauseTableEncoder(null!));
        Assert.Throws<ArgumentNullException>("method", () => encoder.Encode(null!, group, NoFilters, types));
        Assert.Throws<ArgumentNullException>("group", () => encoder.Encode(method, null!, NoFilters, types));
        Assert.Throws<ArgumentNullException>("filters", () => encoder.Encode(method, group, null!, types));
        Assert.Throws<ArgumentNullException>("types", () => encoder.Encode(method, group, NoFilters, null!));
    }

    private static ExceptionClauseTable Encode(IReadOnlyDictionary<ExceptionClauseKey, int> filters, params ImmutableArray<StructuredExceptionClause> clauses)
    {
        var group = Group(clauses);
        return ExceptionGroupShapes.Tables().Encode(ExceptionGroupShapes.Method([group], [group.Id]), group, filters, new TypeLayouts());
    }

    private static StructuredExceptionGroup Group(params ImmutableArray<StructuredExceptionClause> clauses) => ExceptionGroupShapes.Group(0, [], clauses);

    private static StructuredExceptionClause Clause(CilExceptionRegionKind kind) =>
        ExceptionGroupShapes.Clause(kind, StructuredSequence.Empty, kind == CilExceptionRegionKind.Filter ? StructuredSequence.Empty : null);

    private sealed class TypeLayouts : ITypeLayoutProvider
    {
        public ProgramNumber StringTypeId => throw new NotSupportedException();
        public ProgramNumber TypeTypeId => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => type.Equals(Number) ? new(4, 16, []) : throw new NotSupportedException();
        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout) => throw new NotSupportedException();
        public ObjectLayout GetObjectLayout(EntityKey type) => type == Token ? new(7, 16, []) : throw new NotSupportedException();
    }
}
