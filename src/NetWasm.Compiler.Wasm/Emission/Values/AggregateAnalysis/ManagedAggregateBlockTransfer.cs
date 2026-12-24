// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

internal sealed class ManagedAggregateBlockTransfer(
    IManagedAggregateRootObligationRecorder rootObligations,
    IManagedAggregateProducedValueCounter produced,
    IManagedAggregateOutgoingKindReader outgoingKinds,
    IManagedAggregateInstructionTransfer instructions,
    IManagedAggregateBlockExitTransfer exits) : IManagedAggregateBlockTransfer
{
    private readonly IManagedAggregateRootObligationRecorder _rootObligations = rootObligations ??
        throw new ArgumentNullException(nameof(rootObligations));
    private readonly IManagedAggregateProducedValueCounter _produced = produced ??
        throw new ArgumentNullException(nameof(produced));
    private readonly IManagedAggregateOutgoingKindReader _outgoingKinds = outgoingKinds ??
        throw new ArgumentNullException(nameof(outgoingKinds));
    private readonly IManagedAggregateInstructionTransfer _instructions = instructions ??
        throw new ArgumentNullException(nameof(instructions));
    private readonly IManagedAggregateBlockExitTransfer _exits = exits ??
        throw new ArgumentNullException(nameof(exits));

    public ManagedAggregateFlowState Apply(
        StructuredBlockId blockId,
        ManagedAggregateFlowState entry,
        ManagedAggregateAnalysisSession session)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(session);
        var method = session.Request.Method;
        var block = method.Blocks[blockId];
        var stack = entry.Stack.ToList();
        var locals = entry.Locals.ToBuilder();
        for (var index = 0; index < block.Instructions.Length; index++)
        {
            var instruction = block.Instructions[index];
            _rootObligations.Record(instruction.Offset, stack, locals, session);
            var produced = _produced.Count(instruction);
            var outgoingKinds = _outgoingKinds.Read(method, block, index);
            var consumed = stack.Count + produced - outgoingKinds.Length;
            if (consumed < 0 || consumed > stack.Count)
            {
                throw new InvalidOperationException(
                    $"Aggregate value analysis disagrees with the validated CIL stack " +
                    $"at IL_{instruction.Offset:x4} ({instruction.Operation}): " +
                    $"entry={stack.Count}, produced={produced}, " +
                    $"outgoing={outgoingKinds.Length}.");
            }
            _instructions.Apply(new(blockId, instruction, produced, consumed, outgoingKinds), stack, locals, session);
        }

        _exits.Apply(method, block, stack, locals, session);
        return new([.. stack], locals.ToImmutable());
    }
}
