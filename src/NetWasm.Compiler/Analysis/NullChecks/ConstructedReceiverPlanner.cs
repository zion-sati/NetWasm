// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks;

internal interface IConstructedReceiverPlanner
{
    // The offsets of the field accesses, callvirts and direct constructor calls
    // whose object cannot be null.
    ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow, bool thisIsNonNull);
}

// newobj never produces null, so an access of the object it pushed, or of a copy
// dup made, needs no null check; nor does an access through a local or argument
// that the block itself stored such an object to, or that is stored exactly once,
// with such an object, in a block that dominates the access's own and so ran
// before it. A this that the callers have proven non-null, as a method's is when
// every call of it checks or proves its receiver, counts as such an object while
// the method never stores to it or exposes its address. A handler or filter
// begins where control arrives from wherever its protected block throws, and
// the dominance roots each of their first blocks, so no store in a protected
// block proves a read in its handler, and their stacks start unknown. Any other
// block starts with what all its predecessors left on the stack, as a receiver
// pushed before an argument with branches in it (an inlined range check) reaches
// the call after them, when each predecessor came first in reverse postorder; a
// loop's back edge leaves the block's stack unknown. A value carried from another
// block keeps the block that loaded it, and a store to its slot on the way makes
// it unknown, so only the block that loaded it decides what it held.
internal sealed class ConstructedReceiverPlanner(
    IReceiverSlotScanner slots,
    IReceiverBlockOrderer order,
    IReceiverBlockScanner blocks,
    IDominatingStoreProver stores) : IConstructedReceiverPlanner
{
    private readonly IReceiverSlotScanner _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IReceiverBlockOrderer _order = order ?? throw new ArgumentNullException(nameof(order));
    private readonly IReceiverBlockScanner _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IDominatingStoreProver _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow, bool thisIsNonNull)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var scan = new ReceiverScan(_slots.Scan(graph.MethodBody, thisIsNonNull), ImmutableHashSet.CreateBuilder<int>(), [], [], []);
        foreach (var block in _order.Order(graph))
        {
            _blocks.Scan(controlFlow, graph.GetBlock(block), scan);
        }
        scan.Proven.UnionWith(_stores.Prove(graph, scan.Unproven, scan.ConstructedStores));
        return scan.Proven.ToImmutable();
    }
}
