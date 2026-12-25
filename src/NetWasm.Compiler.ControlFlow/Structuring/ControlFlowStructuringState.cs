// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal sealed class ControlFlowStructuringState(ValidatedControlFlowGraph validated)
{
    internal ValidatedControlFlowGraph Validated { get; } = validated;

    internal ControlFlowGraph Graph => Validated.Graph;

    internal ControlFlowGraph ContinuationGraph { get; init; } = validated.Graph;

    internal Dictionary<int, LoopRegion> LoopsByHeader { get; } = [];

    internal HashSet<int> SuppressedLoopHeaders { get; } = [];

    internal Stack<int> LoopExitTargets { get; } = new();

    internal Stack<int> LoopContinueTargets { get; } = new();

    internal Stack<ImmutableHashSet<int>> ActiveDispatchers { get; } = new();

    // The label scope code is being built in. A dispatcher's blocks and an exception region's bodies are emitted apart
    // from the code around them, so a branch inside one cannot reach a label outside it: each starts its own scope, as
    // a group's continuation dispatcher does (built once, it is placed wherever its group is). Another dispatcher's
    // exits are emitted with the code around it, in its scope.
    internal int LabelScope { get; private set; }

    // Where falling out of the sequence being built goes on to (StructuredControlFlowBuilder).
    internal int? FallsOutTo { get; set; }

    // The structured code is built on a heap stack: the builder and its sequence steps call each other once per level
    // of nesting, as deep as the method's ifs, loops and dispatchers, and the browser compiler builds on the engine's
    // stack. Each yields its nested builds as calls (HeapRecursion) and reads their drafts with Returned.
    internal HeapRecursion<object?> Calls { get; } = new();

    // What the last call returned.
    internal T Returned<T>() => (T)Calls.Result!;

    private int _labelScopes;

    // The exits of the loops whose structure is being built, each with its loop's label scope. Code in a loop nested in
    // one that reaches its exit leaves every loop up to that one, by a branch to a label after it, when both are in the
    // same scope.
    internal Dictionary<int, int> EnclosingLoopExits { get; } = [];

    // The enclosing loop exits code has branched to: the loop with that exit is wrapped in a labeled block ending there.
    internal HashSet<int> BranchedLoopExits { get; } = [];

    // Where the sequences being built fall out to, each with its sequence's label scope and the number of loops being
    // built around it. Code in a loop nested in such a sequence that reaches where the sequence falls out to, as a loop
    // in an if's arm that leaves for the if's join, leaves every loop up to the sequence by a branch to a label ending
    // the sequence, when both are in the same scope: ending the loop's own sequence there would continue the loop.
    internal Dictionary<int, (int Scope, int Loops)> SequenceExits { get; } = [];

    // The sequence exits code has branched to: the sequence that falls out there is wrapped in a labeled block ending
    // there.
    internal HashSet<int> BranchedSequenceExits { get; } = [];

    // Starts a label scope and returns the one it replaces, for EndLabelScope to restore.
    internal int BeginLabelScope()
    {
        var enclosing = LabelScope;
        LabelScope = ++_labelScopes;
        return enclosing;
    }

    internal void EndLabelScope(int enclosing) => LabelScope = enclosing;


    internal HashSet<int> ContinuationOwnedBlocks { get; } = [];

    internal HashSet<int> ClaimedBlockBodies { get; } = [];

    // The blocks copied so far into arms that share them (BudgetedBranchJoinSelector).
    internal int CopiedBlocks { get; set; }


    // The blocks a loop that crosses a protected boundary has emitted; such a loop built first clips them from its body.
    // Claims made while a protected block's continuation is structured are undone after it (ExceptionGroupStructurer).
    internal UndoableBlockSet BoundaryClaimedBlockBodies { get; } = new();

    internal HashSet<int> BoundaryOwnedBlocks { get; } = [];

    internal Dictionary<ImmutableHashSet<int>, Dictionary<int, DominatorTree>> PostDominators { get; } = [];

    internal Dictionary<ImmutableHashSet<int>, Dictionary<(int Start, int Stop), Dictionary<int, int>>> Distances { get; } = [];

    internal Dictionary<int, StructuredExceptionGroupDraft> ExceptionGroupsByEntry { get; set; } = [];

    // A group with a pending continuation dispatcher, as it is laid out inside an enclosing dispatcher that holds all
    // its continuations, without one (ExceptionRegionSequenceStepExecutor): one copy per group, however often it is
    // placed.
    internal Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft> EnclosedExceptionGroups { get; } =
        new(ReferenceEqualityComparer.Instance);

    // The same group as it is laid out on its own, with its dispatcher built: one copy and one dispatcher per group.
    internal Dictionary<StructuredExceptionGroupDraft, StructuredExceptionGroupDraft> DispatchedExceptionGroups { get; } =
        new(ReferenceEqualityComparer.Instance);

    internal Dictionary<int, ImmutableHashSet<int>> DispatchersByNode { get; set; } = [];

    // Whether each dispatcher holds a whole scope (ScopeDispatcherStateBuilder). A scope that starts with a protected
    // block then enters its dispatcher first, so that the block's leaves go on through it. Otherwise a protected block
    // that a dispatcher holds is laid out before it, with its continuations' own code after it.
    internal bool DispatchesScopes { get; init; }
}
