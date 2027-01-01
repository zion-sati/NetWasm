// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Draft;

internal sealed record StructuredMethodDraft(
    ValidatedControlFlowGraph ValidatedGraph,
    StructuredSequenceDraft Body,
    ImmutableArray<StructuredExceptionGroupDraft> ExceptionGroups,
    ImmutableArray<StructuredExceptionPartDraft> BodyParts);

internal sealed record StructuredExceptionGroupDraft(
    int TryOffset,
    int TryLength,
    ImmutableArray<StructuredExceptionPartDraft> ProtectedParts,
    ImmutableArray<StructuredExceptionClauseDraft> Clauses,
    ImmutableArray<StructuredExceptionContinuationDraft> NormalContinuations)
{
    public StructuredDispatcherDraft? ContinuationDispatcher { get; init; }

    // The dispatcher the group's continuations need, before it is built: the group is laid out either inside an
    // enclosing dispatcher that holds them, and needs none, or on its own, where its dispatcher is built
    // (ExceptionRegionSequenceStepExecutor). Building one for each group of a row, each over the code to the method's
    // end, before knowing which are enclosed, made a row of groups cost the square of its length.
    public PendingContinuationDispatcher? PendingContinuationDispatcher { get; init; }

    // Where the code after the group goes on: after its dispatcher, or where its continuations' own code meets.
    public int? ContinuationJoinBlock { get; init; }
}

// A dispatcher over the blocks the targets of a group, whose own code ends at extent, reach before end. It is built where
// the group is placed (IContinuationDispatcherBuilder).
internal sealed record PendingContinuationDispatcher(ImmutableArray<int> Targets, int Extent, int End);

// The dispatcher as built, and the block the code after it goes on at; without one nothing follows it.
internal sealed record ContinuationDispatch(StructuredDispatcherDraft Dispatcher, int? Join);

internal sealed record StructuredExceptionContinuationDraft(
    int TargetOffset,
    StructuredSequenceDraft Body);

internal abstract record StructuredExceptionPartDraft;

internal sealed record StructuredExceptionCodeDraft(StructuredSequenceDraft Body)
    : StructuredExceptionPartDraft;

internal sealed record StructuredNestedExceptionGroupDraft(StructuredExceptionGroupDraft Group)
    : StructuredExceptionPartDraft;

internal sealed record StructuredExceptionClauseDraft(
    CilExceptionRegion Region,
    StructuredSequenceDraft HandlerBody,
    StructuredSequenceDraft? FilterBody);

internal abstract record StructuredRegionDraft;

internal sealed record StructuredSequenceDraft(ImmutableArray<StructuredRegionDraft> Regions)
    : StructuredRegionDraft
{
    public static StructuredSequenceDraft Empty { get; } = new([]);
}

internal sealed record StructuredBlockDraft(
    BasicBlock Block,
    bool IsOriginal = true) : StructuredRegionDraft;

internal sealed record StructuredLoopBreakDraft : StructuredRegionDraft;

internal sealed record StructuredLoopContinueDraft : StructuredRegionDraft;

internal sealed record StructuredDispatcherContinueDraft(int TargetBlock) : StructuredRegionDraft;

// A branch to NextBlock inside Body leaves the block, and NextBlock's code
// follows it. OriginBlock is set when NextBlock is a copy that splitting an
// irreducible cycle made, numbered past the method's blocks: the block whose
// code the copy runs. It is also set when NextBlock is only the end of code
// laid out with labels: the block that code starts at.
internal sealed record StructuredLabeledBlockDraft(int NextBlock, StructuredSequenceDraft Body)
    : StructuredRegionDraft
{
    public int? OriginBlock { get; init; }
}

// A branch to HeaderBlock inside Body starts Body again; Body begins with
// HeaderBlock's code and never reaches its end. OriginBlock is set as a
// labeled block's is, when HeaderBlock is a copy.
internal sealed record StructuredLabeledLoopDraft(int HeaderBlock, StructuredSequenceDraft Body)
    : StructuredRegionDraft
{
    public int? OriginBlock { get; init; }
}

// A branch to the enclosing labeled block or loop that names TargetBlock.
internal sealed record StructuredLabelBranchDraft(int TargetBlock) : StructuredRegionDraft;

// A switch through a table: Head computes the value, and Chain holds the blocks of its decoded cases (each case's test,
// the pop before its branch, and the final pop when it does nothing else); the value branches to Cases[value], each an
// enclosing labeled block's NextBlock, or to Default past the last case.
internal sealed record StructuredSwitchDraft(
    BasicBlock Head,
    ImmutableArray<BasicBlock> Chain,
    ImmutableArray<int> Cases,
    int Default) : StructuredRegionDraft
{
    public bool IsOriginal { get; init; } = true;
}

internal sealed record StructuredExceptionRegionDraft(
    StructuredExceptionGroupDraft Group,
    int? FallthroughContinuationIndex) : StructuredRegionDraft
{
    public ImmutableHashSet<int> DispatcherContinuations { get; init; } = [];
}

internal sealed record StructuredDispatcherDraft(
    int? EntryBlock,
    ImmutableArray<StructuredDispatcherBlockDraft> Blocks,
    ImmutableArray<StructuredDispatcherExitDraft> Exits) : StructuredRegionDraft;

internal sealed record StructuredDispatcherBlockDraft(
    BasicBlock Block,
    int? WhenTrue,
    int? WhenFalse)
{
    public bool IsOriginal { get; init; } = true;
}

internal sealed record StructuredDispatcherExitDraft(
    int TargetBlock,
    StructuredSequenceDraft Body);

internal sealed record StructuredIfDraft(
    BasicBlock ConditionBlock,
    StructuredSequenceDraft WhenTrue,
    StructuredSequenceDraft WhenFalse) : StructuredRegionDraft
{
    public bool IsOriginal { get; init; } = true;
}

// A null ConditionBlock is an unconditional loop that leaves only through
// breaks, returns or exception-region continuations; ContinueBody and ExitBody
// stay empty.
internal sealed record StructuredLoopDraft(
    BasicBlock? ConditionBlock,
    bool ContinueWhenConditionTrue,
    StructuredSequenceDraft Body,
    StructuredSequenceDraft ContinueBody,
    StructuredSequenceDraft ExitBody) : StructuredRegionDraft
{
    public bool IsOriginal { get; init; } = true;
}

internal sealed record StructuredPostTestLoopDraft(
    StructuredSequenceDraft Body,
    BasicBlock ConditionBlock,
    bool ContinueWhenConditionTrue,
    StructuredSequenceDraft ContinueBody,
    StructuredSequenceDraft ExitBody) : StructuredRegionDraft
{
    public bool IsOriginal { get; init; } = true;
}
