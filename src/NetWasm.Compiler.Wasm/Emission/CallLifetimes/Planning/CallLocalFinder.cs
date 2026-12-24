// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;

internal sealed class CallLocalFinder(
    ICallingInstructionClassifier calls,
    ILiveLocalTransfer live,
    ILocalOriginTransfer origins) : ICallLocalFinder
{
    private readonly ICallingInstructionClassifier _calls =
        calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ILiveLocalTransfer _live =
        live ?? throw new ArgumentNullException(nameof(live));
    private readonly ILocalOriginTransfer _origins =
        origins ?? throw new ArgumentNullException(nameof(origins));

    public ImmutableDictionary<int, ImmutableArray<int>> Find(
        LoopedBody body, ImmutableHashSet<int> candidates, CallLifetimeFlow flow)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(flow);
        var graph = body.Graph;
        var calls = ImmutableDictionary.CreateBuilder<int, ImmutableArray<int>>();
        foreach (var index in graph.ReachableBlocks.Order())
        {
            if (body.Blocks.Contains(index))
            {
                continue;
            }
            var block = graph.GetBlock(index);
            var live = new HashSet<int>(flow.LiveOut[index]);
            var liveAtCalls = new Dictionary<int, HashSet<int>>();
            // Every instruction that calls is a point to preserve at, allocations included: the first call after the
            // loop must find the value already stored, or the value is live across that call and the engine keeps it
            // on the stack inside the loop.
            foreach (var instruction in block.Instructions.Reverse())
            {
                if (_calls.Calls(instruction))
                {
                    liveAtCalls.Add(instruction.Offset, new(live));
                }
                _live.Transfer(instruction, candidates, live);
            }
            var origins = new HashSet<int>(flow.OriginsIn[index]);
            foreach (var instruction in block.Instructions)
            {
                if (liveAtCalls.TryGetValue(instruction.Offset, out var after))
                {
                    var selected = origins.Where(after.Contains).Order().ToImmutableArray();
                    if (!selected.IsEmpty)
                    {
                        calls.Add(instruction.Offset, selected);
                    }
                }
                _origins.Transfer(instruction, candidates, origins, inLoop: false);
            }
        }
        return calls.ToImmutable();
    }
}
