// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Runs a block's instructions, each by the first runner that takes it. The runner of a kind comes before the one that
// keeps any instruction as it is, which is last.
internal sealed class StateBlockEvaluator(IEnumerable<IStateInstructionRunner> runners, IStateNumberEraser erased) : IStateBlockEvaluator
{
    private readonly ImmutableArray<IStateInstructionRunner> _runners =
        [.. runners ?? throw new ArgumentNullException(nameof(runners))];
    private readonly IStateNumberEraser _erased = erased ?? throw new ArgumentNullException(nameof(erased));

    public StateStep? Evaluate(StateThreadedMethod method, StatePoint point)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(point);
        var block = method.Graph.Blocks[point.Block];
        var walk = new StateWalk(method.Locals, point) { Stored = method.Stored, Counting = method.Counting };
        foreach (var instruction in block.Instructions)
        {
            if (!Run(walk, instruction)) return null;
        }
        // A block that ends in no transfer goes on into the block after it.
        if (block.Terminator.Operand is not CilOperand.BranchTarget && !method.Graph.Successors[point.Block].IsEmpty)
        {
            walk.Next = block.Terminator.NextOffset;
        }
        // The state's values on the stack cross to the next block known, not pushed.
        foreach (var value in walk.Stack.Where(static value => value.FromState)) _erased.Erase(walk, value);
        return new([.. walk.Kept.OfType<CilInstruction>()], walk.Taken, walk.Next, [.. walk.Values],
            [.. walk.Stack.Reverse().Select(static value => value.FromState ? value.Number : null)], walk.Decided);
    }

    // An instruction no runner takes ends the walk.
    private bool Run(StateWalk walk, CilInstruction instruction)
    {
        foreach (var runner in _runners)
        {
            if (runner.Run(walk, instruction) is { } done) return done;
        }
        return false;
    }
}
