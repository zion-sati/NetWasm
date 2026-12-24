// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An element load or address takes its index on top of the stack, a store under the value it stores. The index is a
// local when the instruction that pushed it, on every path, is an ldloc of that local, or a mark (IVersionMarkReader)
// whose first argument is: a mark returns that argument and does nothing else. Any other producer, such as the
// subtraction of a read at i - 1, computes the index. One pass over the body; each mark is on one access's chain.
internal sealed class ElementIndexLocalFinder(IStackValueOriginAnalysis origins, IVersionMarkReader marks) :
    IElementIndexLocalFinder
{
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IVersionMarkReader _marks = marks ?? throw new ArgumentNullException(nameof(marks));

    public IReadOnlyDictionary<int, int> Find(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        var values = _origins.Analyze(controlFlow);
        var found = new Dictionary<int, int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var below = instructions[index].Operation switch
            {
                CilOperation.LoadArrayElement or CilOperation.LoadArrayElementAddress or
                    CilOperation.LoadArrayElementReference => 1,
                CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => 2,
                _ => 0,
            };
            if (below != 0 && Local(instructions, values, index, values.Producers[index].Length - below) is { } local)
            {
                found.Add(instructions[index].Offset, local);
            }
        }
        return found;
    }

    // A mark's first argument lies as many slots below the top of its entry stack as the mark takes arguments.
    private int? Local(ImmutableArray<CilInstruction> instructions, StackValueOrigins values, int consumer, int slot)
    {
        while (values.Producer(consumer, slot) is { } producer)
        {
            var instruction = instructions[producer];
            if (instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } })
            {
                return local;
            }
            var arguments = _marks.Read(instruction);
            if (arguments == 0) return null;
            consumer = producer;
            slot = values.Producers[producer].Length - arguments;
        }
        return null;
    }
}
