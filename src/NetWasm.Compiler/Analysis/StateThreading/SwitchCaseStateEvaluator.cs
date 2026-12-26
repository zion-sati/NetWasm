// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A block that starts a case of a switch on a known state goes straight to the state's case, or past the last case: each
// case of a chain is a block, so a machine of n states would otherwise run through n of them for each of its n states.
internal sealed class SwitchCaseStateEvaluator(IStateBlockEvaluator blocks) : IStateBlockEvaluator
{
    private readonly IStateBlockEvaluator _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));

    public StateStep? Evaluate(StateThreadedMethod method, StatePoint point)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(point);
        var block = method.Graph.Blocks[point.Block];
        if (!method.Cases.ByOffset.TryGetValue(block.StartOffset, out var first) || point.Stack is not [.. var below, { } state])
        {
            return _blocks.Evaluate(method, point);
        }
        var instructions = method.Graph.MethodBody.Instructions;
        // The case's own pop takes the state, and so does the pop after the last case, which is still to run.
        return state >= first.Index && state < first.Count
            ? new([], Taken: null, LoweredSwitchChain.Target(instructions, first.Start, state), point.Values, below, Decided: true)
            : new([], Taken: null, instructions[first.Start + first.Count * LoweredSwitchChain.CaseLength].Offset, point.Values,
                point.Stack, Decided: true);
    }
}
