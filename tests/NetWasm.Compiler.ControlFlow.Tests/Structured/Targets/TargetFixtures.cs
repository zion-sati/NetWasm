// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured.Targets;

// Hand-written structured methods: the rules under test read only blocks, exits and regions.
internal static class TargetFixtures
{
    public static StructuredBlockExit Return => new StructuredTerminalExit(I(0, CilOperation.Return));

    public static StructuredBlockExit EndFinally => new StructuredTerminalExit(I(0, CilOperation.EndFinally));

    public static StructuredBlockExit Jump(int target) => new StructuredBranchExit(0, Id(target));

    public static StructuredBlockExit Leave(int target) => new StructuredLeaveExit(0, Id(target));

    public static StructuredBlockExit Condition(int taken, int notTaken) => new StructuredConditionalExit(
        new(0, CilOperation.BranchIfTrue, 0, CliValueKind.I4, null), Id(taken), Id(notTaken));

    public static StructuredBlockId Id(int value) => new(value);

    public static StructuredMethod Method(params StructuredBlockExit[] exits) =>
        Structurize(Body(CliValueKind.Void, 0, [], I(0, CilOperation.Return))) with
        {
            EntryBlock = Id(0),
            Blocks = exits.Select((exit, index) => new StructuredBlockDefinition(Id(index), index, [], [], exit) { EndOffset = index + 1 })
                .ToImmutableDictionary(block => block.Id),
        };

    public static StructuredSequence Sequence(params StructuredRegion[] regions) => new([.. regions]);

    public static StructuredBlockOccurrence At(
        int block, StructuredBlockRole role = StructuredBlockRole.Owner, int? continuation = null) =>
        new(Id(block), role, continuation is { } value ? new StructuredContinuationId(value) : null);

    public static StructuredCode Code(int block) => new(At(block));

    public static StructuredExceptionGroup Group(int id, int? parent, params StructuredExceptionContinuation[] continuations) =>
        new(new(id), parent is { } outer ? new StructuredExceptionGroupId(outer) : null, 0, 1, [], [], [.. continuations], null, null);

    public static StructuredExceptionContinuation Continuation(int id, int target) =>
        new(new(id), 0, Id(target), StructuredSequence.Empty);

    public static StructuredMethod With(this StructuredMethod method, params StructuredExceptionGroup[] groups) =>
        method with { ExceptionGroups = groups.ToImmutableDictionary(group => group.Id) };
}
