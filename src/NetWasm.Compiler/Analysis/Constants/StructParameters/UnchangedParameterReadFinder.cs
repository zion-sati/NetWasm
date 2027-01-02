// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

// A store to the argument, or an address of it used for more than a read, may change it then or at any time later. The
// reads such an instruction cannot run before see what the caller passed: `if (!format.IsDefault) format.Format(...)`
// tests the caller's format although Format takes its address.
internal sealed class UnchangedParameterReadFinder(IParameterAddressReadDecider addresses) : IUnchangedParameterReadFinder
{
    private readonly IParameterAddressReadDecider _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public ImmutableArray<int> Find(ManagedMethodBody method, int argument)
    {
        ArgumentNullException.ThrowIfNull(method);
        var instructions = method.Body.Instructions;
        var reads = new Dictionary<int, int>();
        var changes = new HashSet<int>();
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operand: CilOperand.Index { Value: var used } } instruction || used != argument) continue;
            if (instruction.Operation == CilOperation.StoreArgument) changes.Add(instruction.Offset);
            else if (instruction.Operation != CilOperation.LoadArgumentAddress) continue;
            else if (_addresses.ReadsOnly(instructions, position)) reads.Add(instruction.Offset, position);
            else changes.Add(instruction.Offset);
        }
        if (reads.Count == 0) return [];
        if (changes.Count == 0) return [.. reads.Values];
        // A method with an exception filter keeps its reads as they are.
        if (method.Body.ExceptionRegions.Any(static region => region.Kind == CilExceptionRegionKind.Filter)) return [];
        var graph = method.ControlFlow.Graph;
        var entered = BlocksAfter(graph, changes);
        var unchanged = ImmutableArray.CreateBuilder<int>();
        foreach (var block in graph.Blocks)
        {
            if (entered.Contains(block.Index)) continue;
            foreach (var instruction in block.Instructions)
            {
                if (changes.Contains(instruction.Offset)) break;
                if (reads.TryGetValue(instruction.Offset, out var position)) unchanged.Add(position);
            }
        }
        return unchanged.ToImmutable();
    }

    // The blocks control can enter once one of the changes has run.
    private static HashSet<int> BlocksAfter(ControlFlowGraph graph, HashSet<int> changes)
    {
        var entered = new HashSet<int>();
        var pending = new Stack<int>();
        foreach (var block in graph.Blocks)
        {
            if (block.Instructions.Any(instruction => changes.Contains(instruction.Offset))) Leave(block.Index);
        }
        while (pending.TryPop(out var block)) Leave(block);
        return entered;

        void Leave(int block)
        {
            foreach (var successors in (ReadOnlySpan<BlockEdgeDictionary>)
                [graph.Successors, graph.ExceptionalSuccessors, graph.FinallySuccessors])
            {
                foreach (var successor in successors[block])
                {
                    if (entered.Add(successor)) pending.Push(successor);
                }
            }
        }
    }
}
