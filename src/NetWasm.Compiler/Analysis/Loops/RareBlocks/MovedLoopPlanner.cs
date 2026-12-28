// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.CheckedSpans;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// The loops whose rare block is behind them and goes back through the loads ahead of them. What such a loop still does for each
// element it adds is a null check of the element's address in the builder's span. Only the rare block changes the span, and it
// comes past a test ahead of the loop, so one test between two rare blocks is enough.
internal sealed class MovedLoopPlanner(
    IMethodBranchLayoutReader layouts,
    IJumpEnteredLoopFinder loops,
    ILocalFieldLoadReader loads,
    ICheckedSpanAccessFinder accesses,
    ISpanAddressTestWriter tests,
    int copyBudget) : ILoopInvariantSlotPlanner
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IJumpEnteredLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly ILocalFieldLoadReader _loads = loads ?? throw new ArgumentNullException(nameof(loads));
    private readonly ICheckedSpanAccessFinder _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly ISpanAddressTestWriter _tests = tests ?? throw new ArgumentNullException(nameof(tests));

    public ImmutableArray<InvariantSlotLoop> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var body = controlFlow.Graph.MethodBody;
        var layout = _layouts.Read(body);
        var moved = _loops.Find(body.Instructions, layout.Indices, copyBudget).Where(loop => !loop.Nested && IsMoved(layout, loop)).ToArray();
        var found = _accesses.Find(body, layout, moved);
        return [.. moved.Where(loop => found.ContainsKey(loop.Head)).Select(loop =>
            new InvariantSlotLoop(loop.Head, loop.Condition, loop.Back, loop.Entries, [], Nested: false) { Ranges = _tests.Write(found[loop.Head]) })];
    }

    private bool IsMoved(MethodBranchLayout layout, ShapedLoop loop)
    {
        var jump = loop.Head - 1;
        var again = jump - _loads.Read(layout, jump).Sum(static load => load.Code.Length);
        return again < jump && layout.Sources.TryGetValue(again, out var sources) && sources.Any(source => source > loop.Back);
    }
}
