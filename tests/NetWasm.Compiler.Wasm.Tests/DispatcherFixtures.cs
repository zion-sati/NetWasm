// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

// The dispatchers the branch table tests plan, and the planner over the real actors.
internal static class DispatcherFixtures
{
    public static DispatcherBranchTablePlanner Planner() =>
        new(new DispatcherBlockOrderer(), new DispatcherTableAdmission(), new DispatcherTransitionPlanner());

    public static StructuredDispatcher Dispatcher(
        IEnumerable<StructuredDispatcherBlock> blocks,
        params StructuredDispatcherExit[] exits) => new(
        new StructuredBlockId(0),
        blocks.ToImmutableArray(),
        exits.ToImmutableArray());

    public static StructuredDispatcherBlock Block(
        int index,
        int? whenTrue,
        int? whenFalse = null) => new(
        Occurrence(index),
        whenTrue is { } trueTarget ? new StructuredBlockId(trueTarget) : null,
        whenFalse is { } falseTarget ? new StructuredBlockId(falseTarget) : null);

    public static StructuredBlockOccurrence Occurrence(int index) => new(
        new StructuredBlockId(index),
        StructuredBlockRole.Owner);

    // An exit with no code of its own: a branch straight to it can leave the dispatcher.
    public static StructuredDispatcherExit EmptyExit(int target) => new(new StructuredBlockId(target), StructuredSequence.Empty);

    // An exit that runs code, so a transition to it must dispatch again.
    public static StructuredDispatcherExit PopulatedExit(int target) => new(
        new StructuredBlockId(target),
        new StructuredSequence([new StructuredCode(Occurrence(target + 100))]));

    // The cases the planner makes of a dispatcher: its exits, then its blocks in the order given.
    public static ImmutableArray<DispatcherCandidate> Candidates(StructuredDispatcher dispatcher) =>
    [
        .. dispatcher.Exits.Select(exit => new DispatcherCandidate(exit.Target.Value, exit, null)),
        .. dispatcher.Blocks.Select(block => new DispatcherCandidate(block.Occurrence.Block.Value, null, block)),
    ];
}
