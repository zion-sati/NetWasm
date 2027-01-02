// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

public readonly record struct StructuredBlockId(int Value);

public readonly record struct StructuredExceptionGroupId(int Value);

public readonly record struct StructuredContinuationId(int Value);

public sealed record StructuredMethodHeader(
    MethodDefinitionModel Method,
    MethodInstanceModel? MethodInstance,
    int MaxStack,
    ImmutableArray<CliValueKind> Locals,
    ImmutableArray<CliTypeIdentity> LocalSignatureTypes,
    ImmutableArray<CilInstruction> Instructions)
{
    public ArrayBoundsProof? ArrayBoundsProof { get; init; }

    public IntegerCheckProof? IntegerCheckProof { get; init; }

    // Whether locals start zeroed and localloc returns zeroed memory: the body's localsinit flag.
    public bool InitializesLocals { get; init; }

    // The header of a method that stands in for its structured form. It has no body, so whoever asks one for its
    // locals or instructions fails.
    public static StructuredMethodHeader Of(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return new(method.Definition, method, 0, default, default, default);
    }

    // The header structuring gives a method body.
    public static StructuredMethodHeader Of(CilMethodBody source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new(
            source.Method,
            source.MethodInstance,
            source.MaxStack,
            source.Locals,
            source.LocalSignatureTypes,
            source.Instructions)
        {
            ArrayBoundsProof = source.ArrayBoundsProof,
            IntegerCheckProof = source.IntegerCheckProof,
            InitializesLocals = source.InitializesLocals,
        };
    }
}

public sealed record StructuredMethod(
    StructuredMethodHeader Header,
    StructuredBlockId EntryBlock,
    ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> Blocks,
    StructuredSequence Body,
    ImmutableArray<StructuredExceptionGroupId> TopLevelExceptionGroups,
    ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup> ExceptionGroups,
    StackDictionary InstructionEntryStacks)
{
    // Set when structuring was deferred because the method's compiled unit is expected to
    // be reused: the method then has its header and its exception groups (all top level,
    // in the order planning reads them, without bodies) but no blocks, and is structured
    // from the outline if it must be emitted after all.
    public StructuredMethodOutline? Outline { get; init; }

    // The instructions a stage that looks at every method reads, which a method that stands in has too.
    public ImmutableArray<CilInstruction> ProgramInstructions => Outline?.Body.Facts.Instructions ?? Header.Instructions;

    // Why the layout in place was rejected, for a method laid out through dispatchers instead: slower code, which the
    // diagnostic trace names, so that a method that should not need it shows.
    public string? RejectedLayout { get; init; }

    // The block the method's structured code names.
    internal StructuredBlockDefinition RequireBlock(StructuredBlockId id) =>
        Blocks.TryGetValue(id, out var block)
            ? block
            : throw new InvalidOperationException("Structured control flow references an unknown block.");

    // A block the structured code reads as a condition.
    internal void RequireConditional(StructuredBlockId id)
    {
        if (RequireBlock(id).Exit is not StructuredConditionalExit)
            throw new InvalidOperationException("A structured condition references a non-conditional block.");
    }
}

/// <summary>What a deferred method is structured from, and how.</summary>
public sealed record StructuredMethodOutline(
    ManagedMethodBody Body,
    NetWasm.Compiler.ComponentModel.Optimization.BranchPrefixDuplicationPolicy BranchPrefixDuplication,
    NetWasm.Compiler.ComponentModel.Optimization.DispatcherEliminationPolicy DispatcherElimination)
{
    // The method that stands in for the structured form until it must be emitted: a
    // header that names it and the given exception groups, all top level in
    // the order given. It has no blocks and is not validated; it is not a structured
    // method until it is structured, which validates it.
    public StructuredMethod StandIn(ImmutableArray<StructuredExceptionGroup> groups)
    {
        var order = ImmutableArray.CreateBuilder<StructuredExceptionGroupId>(groups.Length);
        var byId = ImmutableDictionary.CreateBuilder<StructuredExceptionGroupId, StructuredExceptionGroup>();
        foreach (var group in groups)
        {
            byId.Add(group.Id, group);
            order.Add(group.Id);
        }
        return new StructuredMethod(
            StructuredMethodHeader.Of(Body.Method),
            // The first block of any body.
            new(0),
            ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition>.Empty,
            new StructuredSequence([]),
            order.MoveToImmutable(),
            byId.ToImmutable(),
            StackDictionary.Empty)
        {
            Outline = this,
        };
    }
}

public sealed record StructuredBlockDefinition(
    StructuredBlockId Id,
    int StartOffset,
    ImmutableArray<CilInstruction> Instructions,
    ImmutableArray<CliValueKind> EntryStack,
    StructuredBlockExit Exit)
{
    public required int EndOffset { get; init; }
}

public abstract record StructuredBlockExit
{
    // The blocks the exit continues to along ordinary edges, a leave's target among them.
    public virtual ImmutableArray<StructuredBlockId> GetSuccessors() => [];

    // The offset of the instruction the exit is (a throw, a branch, a leave, a condition), if it is one.
    public virtual int? GetOffset() => null;
}

public sealed record StructuredFallthroughExit(StructuredBlockId? Target) : StructuredBlockExit
{
    public override ImmutableArray<StructuredBlockId> GetSuccessors() => Target is { } target ? [target] : [];
}

public sealed record StructuredBranchExit(int InstructionOffset, StructuredBlockId Target) : StructuredBlockExit
{
    public override ImmutableArray<StructuredBlockId> GetSuccessors() => [Target];

    public override int? GetOffset() => InstructionOffset;
}

public sealed record StructuredConditionalExit(
    StructuredCondition Condition,
    StructuredBlockId WhenTaken,
    StructuredBlockId WhenNotTaken) : StructuredBlockExit
{
    public override ImmutableArray<StructuredBlockId> GetSuccessors() => [WhenTaken, WhenNotTaken];

    public override int? GetOffset() => Condition.InstructionOffset;
}

public sealed record StructuredLeaveExit(
    int InstructionOffset,
    StructuredBlockId Target) : StructuredBlockExit
{
    public override ImmutableArray<StructuredBlockId> GetSuccessors() => [Target];

    public override int? GetOffset() => InstructionOffset;
}

public sealed record StructuredTerminalExit(CilInstruction Instruction) : StructuredBlockExit
{
    public override int? GetOffset() => Instruction.Offset;
}

public sealed record StructuredCondition(
    int InstructionOffset,
    CilOperation Operation,
    int StackSlot,
    CliValueKind LeftKind,
    CliValueKind? RightKind);

public enum StructuredBlockRole
{
    Owner,
    ExecutingReplica,
    RoutingReplica,
}

public sealed record StructuredBlockOccurrence(
    StructuredBlockId Block,
    StructuredBlockRole Role,
    StructuredContinuationId? LeaveContinuation = null);

public abstract record StructuredRegion;

public sealed record StructuredSequence(ImmutableArray<StructuredRegion> Regions) : StructuredRegion;

public sealed record StructuredCode(StructuredBlockOccurrence Occurrence) : StructuredRegion;

public sealed record StructuredLoopBreak : StructuredRegion;

public sealed record StructuredLoopContinue : StructuredRegion;

public sealed record StructuredDispatcherContinue(StructuredBlockId Target) : StructuredRegion;

// A branch to Next inside Body leaves the block (a Wasm block), and Next's
// code follows it. Origin is set when Next is a copy that splitting an
// irreducible cycle made, numbered past the method's blocks: the block whose
// code the copy runs. It is also set when Next is only the end of code laid
// out with labels: the block that code starts at.
public sealed record StructuredLabeledBlock(StructuredBlockId Next, StructuredSequence Body) : StructuredRegion
{
    public StructuredBlockId? Origin { get; init; }
}

// A branch to Header inside Body starts Body again (a Wasm loop); Body begins
// with Header's code and never reaches its end. Origin is set as a labeled
// block's is, when Header is a copy.
public sealed record StructuredLabeledLoop(StructuredBlockId Header, StructuredSequence Body) : StructuredRegion
{
    public StructuredBlockId? Origin { get; init; }
}

// A branch to the enclosing labeled block or loop that names Target.
public sealed record StructuredLabelBranch(StructuredBlockId Target) : StructuredRegion;

// A branch through a table: Head's code leaves the value under its last case test, and the value branches to the
// enclosing labeled block that names Cases[value], or to Default's past the last case. Chain is the decoded cases'
// blocks, which the table replaces and emission leaves out.
public sealed record StructuredSwitch(
    StructuredBlockOccurrence Head,
    ImmutableArray<StructuredBlockOccurrence> Chain,
    ImmutableArray<StructuredBlockId> Cases,
    StructuredBlockId Default) : StructuredRegion;

public sealed record StructuredExceptionRegion(
    StructuredExceptionGroupId Group,
    StructuredContinuationId? FallthroughContinuation) : StructuredRegion
{
    public ImmutableHashSet<StructuredContinuationId> DispatcherContinuations { get; init; } = [];
}

public sealed record StructuredDispatcher(
    StructuredBlockId? EntryBlock,
    ImmutableArray<StructuredDispatcherBlock> Blocks,
    ImmutableArray<StructuredDispatcherExit> Exits) : StructuredRegion;

public sealed record StructuredDispatcherBlock(
    StructuredBlockOccurrence Occurrence,
    StructuredBlockId? WhenTrue,
    StructuredBlockId? WhenFalse);

public sealed record StructuredDispatcherExit(
    StructuredBlockId Target,
    StructuredSequence Body);

public sealed record StructuredIf(
    StructuredBlockOccurrence Condition,
    StructuredSequence WhenTrue,
    StructuredSequence WhenFalse) : StructuredRegion;

// A null Condition is an unconditional loop that leaves only through breaks,
// returns or exception-region continuations; ContinueBody and ExitBody stay empty.
public sealed record StructuredLoop(
    StructuredBlockOccurrence? Condition,
    bool ContinueWhenConditionTrue,
    StructuredSequence Body,
    StructuredSequence ContinueBody,
    StructuredSequence ExitBody) : StructuredRegion;

public sealed record StructuredPostTestLoop(
    StructuredSequence Body,
    StructuredBlockOccurrence Condition,
    bool ContinueWhenConditionTrue,
    StructuredSequence ContinueBody,
    StructuredSequence ExitBody) : StructuredRegion;

public sealed record StructuredExceptionGroup(
    StructuredExceptionGroupId Id,
    StructuredExceptionGroupId? Parent,
    int TryOffset,
    int TryLength,
    ImmutableArray<StructuredExceptionPart> ProtectedParts,
    ImmutableArray<StructuredExceptionClause> Clauses,
    ImmutableArray<StructuredExceptionContinuation> NormalContinuations,
    StructuredDispatcher? ContinuationDispatcher,
    StructuredBlockId? ContinuationJoinBlock)
{
    public ImmutableArray<StructuredBlockId> ProtectedBlocks { get; init; } = [];
}

public sealed record StructuredExceptionContinuation(
    StructuredContinuationId Id,
    int TargetOffset,
    StructuredBlockId Target,
    StructuredSequence Body);

public abstract record StructuredExceptionPart;

public sealed record StructuredExceptionCode(StructuredSequence Body) : StructuredExceptionPart;

public sealed record StructuredNestedExceptionGroup(StructuredExceptionGroupId Group) : StructuredExceptionPart;

public sealed record StructuredExceptionClause(
    CilExceptionRegionKind Kind,
    int HandlerOffset,
    int HandlerLength,
    EntityKey? CatchType,
    int? FilterOffset,
    StructuredSequence HandlerBody,
    StructuredSequence? FilterBody)
{
    public CliTypeIdentity? CatchTypeIdentity { get; init; }

    // CilExceptionRegion.PassThroughLocal.
    public int? PassThroughLocal { get; init; }

    public required StructuredBlockId HandlerBlock { get; init; }

    public StructuredBlockId? FilterBlock { get; init; }
}
