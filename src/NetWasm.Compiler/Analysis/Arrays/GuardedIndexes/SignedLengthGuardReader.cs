// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal sealed class SignedLengthGuardReader(
    IHeldSlotsReader slots,
    IHeldSlotResolver held,
    IArrayLengthLocalFinder lengths,
    ILengthBoundReader bounds,
    IControlFlowDominanceAnalyzer dominance) : ISignedLengthGuardReader
{
    private readonly IHeldSlotsReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IHeldSlotResolver _held = held ?? throw new ArgumentNullException(nameof(held));
    private readonly IArrayLengthLocalFinder _lengths = lengths ?? throw new ArgumentNullException(nameof(lengths));
    private readonly ILengthBoundReader _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));

    public ImmutableArray<SignedLengthGuard> Read(ValidatedControlFlowGraph controlFlow, IReadOnlyList<BasicBlock> reached)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(reached);
        var graph = controlFlow.Graph;
        var branching = reached.Where(static block => IsSigned(block.Instructions[^1])).ToArray();
        if (branching.Length == 0 ||
            !graph.MethodBody.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadArrayLength))
        {
            return [];
        }
        var slots = _slots.Read(controlFlow);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var lengths = _lengths.Find(controlFlow, slots, dominators);
        var branches = branching.Select(static block => block.Instructions[^1].Offset).ToHashSet();
        var places = Enumerable.Range(0, slots.Instructions.Length)
            .Where(index => branches.Contains(slots.Instructions[index].Offset))
            .ToDictionary(index => slots.Instructions[index].Offset);
        var guards = ImmutableArray.CreateBuilder<SignedLengthGuard>();
        foreach (var block in branching)
        {
            var branch = block.Instructions[^1];
            var place = places[branch.Offset];
            var (taken, notTaken) = graph.GetConditionalTargets(block.Index);
            if (taken == notTaken) continue;
            var lengthFirst = branch.Operation is CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfLessThanOrEqualSigned;
            var indexFromTop = lengthFirst ? 0 : 1;
            if (_held.Resolve(slots, slots.Producer(place, indexFromTop), place) is not { } index) continue;
            if (_bounds.Read(slots, lengths, dominators, slots.Producer(place, 1 - indexFromTop), place) is not var (array, lookahead)) continue;
            var holdsWhenTaken = branch.Operation is CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfGreaterThanSigned;
            guards.Add(new(block.Index, branch, indexFromTop,
                new(holdsWhenTaken ? taken : notTaken, new(array, index, lookahead))));
        }
        return guards.ToImmutable();
    }

    private static bool IsSigned(CilInstruction instruction) => instruction.Operation is
        CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
        CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfLessThanOrEqualSigned;
}
