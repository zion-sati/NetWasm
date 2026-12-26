// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets;

// Those with code after them to leave out: not one a stop follows already, which WithheldCodeCutter or NonReturningCallRewriter
// wrote.
internal sealed class WithheldRestFinder : IWithheldRestFinder
{
    public ImmutableArray<ValueEnding> Find(ValueFlowMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return
        [
            .. method.Body.ControlFlow.Graph.Blocks
                .Where(block => method.Waiting[block.Index] is { } waiting && !Stops(block, waiting.Offset))
                .Select(block => method.Waiting[block.Index]!),
        ];
    }

    private static bool Stops(BasicBlock block, int offset) =>
        block.Terminator.Operand is CilOperand.NeverRuns &&
        block.Instructions.Where(instruction => instruction.Offset > offset && instruction.Offset < block.Terminator.Offset)
            .All(static instruction => instruction.Operation is CilOperation.Pop or CilOperation.LoadNull or CilOperation.Nop);
}
