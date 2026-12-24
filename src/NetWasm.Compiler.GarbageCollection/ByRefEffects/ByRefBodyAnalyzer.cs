// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Follows the origins of the aliases on the stack and in the locals along the body's blocks until none grows.
internal sealed class ByRefBodyAnalyzer(
    IByRefInstructionApplier instructions,
    IProducedValueCounter produced) : IByRefBodyAnalyzer
{
    private readonly IByRefInstructionApplier _instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IProducedValueCounter _produced = produced ?? throw new ArgumentNullException(nameof(produced));

    public ByRefBodyEffects Analyze(ByRefBodyRequest request)
    {
        var method = request.Method;
        var marks = new ByRefEffectMarks();

        // Exception handlers can observe byref locals established on exceptional
        // edges. Until that flow is modeled, retaining ownership is the only safe
        // answer for an address-taken or byref argument in such a method.
        if (!method.Body.ExceptionRegions.IsEmpty)
        {
            marks.MarkUnknown([request.Candidates]);
            return new(marks.ToEffects(), marks.Callees);
        }

        var graph = method.ControlFlow.Graph;
        var initialLocals = method.Body.LocalSignatureTypes
            .Select(_ => ImmutableHashSet<int>.Empty)
            .ToImmutableArray();
        var entries = new Dictionary<int, FlowState>();
        var pending = new Queue<int>();
        Merge(graph.Entry.Index, new([], initialLocals));

        while (pending.TryDequeue(out var blockIndex))
        {
            var block = graph.GetBlock(blockIndex);
            var stack = entries[blockIndex].Stack.ToList();
            var locals = entries[blockIndex].Locals.ToBuilder();
            for (var instructionIndex = 0;
                 instructionIndex < block.Instructions.Length;
                 instructionIndex++)
            {
                var instruction = block.Instructions[instructionIndex];
                var produced = _produced.Count(instruction);
                var outgoing = OutgoingKinds(method, block, instructionIndex);
                var consumed = stack.Count + produced - outgoing.Length;
                var producedOrigins = _instructions.Apply(
                    new(request, instruction, stack, locals, consumed == 0 ? [] : [.. stack.Skip(stack.Count - consumed)], outgoing),
                    marks);

                if (instruction.Operation == CilOperation.StoreLocal &&
                    method.Body.LocalSignatureTypes[((CilOperand.Index)instruction.Operand).Value]
                        .StackKind == CliValueKind.ManagedAddress)
                {
                    locals[((CilOperand.Index)instruction.Operand).Value] = stack[^1];
                }

                if (instruction.Operation == CilOperation.Duplicate)
                {
                    stack.Add(producedOrigins);
                    continue;
                }

                var preserved = outgoing.Length - produced;
                stack.RemoveRange(preserved, stack.Count - preserved);
                if (produced != 0)
                {
                    stack.Add(producedOrigins);
                }
            }

            foreach (var successor in graph.Successors[blockIndex])
            {
                Merge(successor, new([.. stack], locals.ToImmutable()));
            }
        }

        return new(marks.ToEffects(), marks.Callees);

        void Merge(int block, FlowState incoming)
        {
            if (!entries.TryGetValue(block, out var existing))
            {
                entries.Add(block, incoming);
                pending.Enqueue(block);
                return;
            }

            var stack = Union(existing.Stack, incoming.Stack);
            var locals = Union(existing.Locals, incoming.Locals);
            if (stack.AsSpan().SequenceEqual(existing.Stack.AsSpan()) &&
                locals.AsSpan().SequenceEqual(existing.Locals.AsSpan()))
            {
                return;
            }
            entries[block] = new(stack, locals);
            pending.Enqueue(block);
        }
    }

    private static ImmutableArray<CliValueKind> OutgoingKinds(
        ManagedMethodBody method,
        BasicBlock block,
        int instructionIndex)
    {
        if (instructionIndex + 1 < block.Instructions.Length)
        {
            return method.ControlFlow.InstructionEntryStacks[
                block.Instructions[instructionIndex + 1].Offset];
        }
        var successors = method.ControlFlow.Graph.Successors[block.Index];
        return successors.IsEmpty ? [] : method.ControlFlow.EntryStacks[successors[0]];
    }

    private static ImmutableArray<ImmutableHashSet<int>> Union(
        ImmutableArray<ImmutableHashSet<int>> first,
        ImmutableArray<ImmutableHashSet<int>> second)
    {
        return [.. first.Select((origins, index) => origins.Union(second[index]))];
    }

    private sealed record FlowState(
        ImmutableArray<ImmutableHashSet<int>> Stack,
        ImmutableArray<ImmutableHashSet<int>> Locals);
}
