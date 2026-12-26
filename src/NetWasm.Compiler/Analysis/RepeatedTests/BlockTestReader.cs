// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RepeatedTests;

// Floating values are left out: one that is not a number lies in no order to another.
internal sealed class BlockTestReader(IBranchOrderReader orders) : IBlockTestReader
{
    private readonly IBranchOrderReader _orders = orders ?? throw new ArgumentNullException(nameof(orders));

    public IReadOnlyDictionary<int, BlockTest> Read(ValidatedControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var body = graph.Graph.MethodBody;
        var indices = Enumerable.Range(0, body.Instructions.Length).ToDictionary(index => body.Instructions[index].Offset);
        var tests = new Dictionary<int, BlockTest>();
        foreach (var block in graph.Graph.ReachableBlocks)
        {
            var code = graph.Graph.GetBlock(block).Instructions;
            var branch = code[^1];
            if (_orders.Read(branch.Operation) is not { } order) continue;
            var operands = branch.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse ? 1 : 2;
            var loads = Loads(code, operands);
            if (loads.Length == operands && graph.InstructionEntryStacks[branch.Offset][^operands..].All(IsOrdered))
            {
                tests.Add(block, new(loads, order, indices[loads[0].Offset], indices[branch.Offset]));
            }
        }
        return tests;
    }

    // The loads right before the block's branch, past nops, as many as it takes; fewer where something else computes one.
    private static ImmutableArray<CilInstruction> Loads(ImmutableArray<CilInstruction> code, int operands) =>
    [
        .. code[..^1]
            .Reverse()
            .Where(static instruction => instruction.Operation != CilOperation.Nop)
            .Take(operands)
            .TakeWhile(static instruction => instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadArgument or
                CilOperation.LoadInt32 or CilOperation.LoadInt64)
            .Reverse(),
    ];

    private static bool IsOrdered(CliValueKind kind) =>
        kind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt or CliValueKind.ManagedReference or CliValueKind.ManagedAddress;
}
