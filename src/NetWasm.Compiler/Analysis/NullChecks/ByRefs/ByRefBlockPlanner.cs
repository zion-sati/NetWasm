// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal sealed class ByRefBlockPlanner(IByRefAccessRecorder accesses, IByRefStackTransfer transfer) : IByRefBlockPlanner
{
    private readonly IByRefAccessRecorder _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IByRefStackTransfer _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));

    public void Plan(ValidatedControlFlowGraph controlFlow, BasicBlock block, ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(state);
        for (var index = 0; index < block.Instructions.Length; index++)
        {
            var instruction = block.Instructions[index];
            if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
            {
                state.Stack.Clear();
                continue;
            }
            if (state.Stack.Count != stack.Length)
            {
                state.Stack.Clear();
                state.Stack.AddRange(Enumerable.Repeat(AddressOrigin.Unknown, stack.Length));
            }
            _accesses.Record(block, index, stack, state, evidence);
            // A load's value is the slot's, where it is a native int, an address or an int32: the next instruction's
            // stack shows which.
            var pushed = instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument && index + 1 < block.Instructions.Length &&
                controlFlow.InstructionEntryStacks.TryGetValue(block.Instructions[index + 1].Offset, out var after) && after.Length != 0
                    ? after[^1]
                    : (CliValueKind?)null;
            _transfer.Transfer(instruction, stack, pushed, block.Index, state, facts, evidence);
        }
    }
}
