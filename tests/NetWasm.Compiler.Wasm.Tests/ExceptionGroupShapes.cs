// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

// Exception groups, clauses and sequences of the shapes the exception group readers and walk are given.
internal static class ExceptionGroupShapes
{
    public static ExceptionGroupEnumerator Enumerator() => new(new ExceptionGroupCodeReader(), new SequenceRegionReader());

    public static FilterFuncletPlanner Funclets() => new(Enumerator(), new StructuredExceptionGroupKeyFactory(), new FilterNamer());
    public static ExceptionClauseTableEncoder Tables() => new(new StructuredExceptionGroupKeyFactory());

    public static FilterCaptureFinder Captures() => new(Enumerator(), new FilterBodyReader());

    public static StructuredSequence Sequence(StructuredExceptionGroup group) =>
        new([new StructuredExceptionRegion(group.Id, null)]);

    public static StructuredBlockOccurrence Occurrence() =>
        new(new StructuredBlockId(0), StructuredBlockRole.Owner);

    public static StructuredExceptionClause Clause(
        CilExceptionRegionKind kind,
        StructuredSequence handler,
        StructuredSequence? filter) =>
        new(kind, 0, 1, null, filter is null ? null : 1, handler, filter)
        {
            HandlerBlock = new StructuredBlockId(0),
            FilterBlock = filter is null ? null : new StructuredBlockId(0),
        };

    public static StructuredExceptionGroup Group(
        int id,
        ImmutableArray<StructuredExceptionPart> parts,
        ImmutableArray<StructuredExceptionClause> clauses = default,
        ImmutableArray<StructuredExceptionContinuation> continuations = default,
        StructuredDispatcher? dispatcher = null) =>
        new(
            new StructuredExceptionGroupId(id),
            null,
            0,
            0,
            parts,
            clauses.IsDefault ? [] : clauses,
            continuations.IsDefault ? [] : continuations,
            dispatcher,
            null)
        {
            ProtectedBlocks = [],
        };

    public static StructuredMethod Method(
        IEnumerable<StructuredExceptionGroup> groups,
        ImmutableArray<StructuredExceptionGroupId> topLevel) =>
        new(
            new StructuredMethodHeader(
                new MethodDefinitionModel(
                    new EntityKey(new AssemblyIdentity("Tests"), 0x06000001),
                    new EntityKey(new AssemblyIdentity("Tests"), 0x02000001),
                    "Run",
                    true,
                    MethodSignatureModel.Create(CliValueKind.Void),
                    1),
                null,
                1,
                [],
                [],
                []),
            new StructuredBlockId(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
            StructuredSequence.Empty,
            topLevel,
            groups.ToImmutableDictionary(group => group.Id),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);

    public sealed record UnrelatedPart : StructuredExceptionPart;
}
