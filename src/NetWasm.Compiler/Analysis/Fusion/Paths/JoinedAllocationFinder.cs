// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal sealed class JoinedAllocationFinder(IReplaceableObjectTypeReader objects, IFilledObjectFinder filled) : IJoinedAllocationFinder
{
    private readonly IReplaceableObjectTypeReader _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IFilledObjectFinder _filled = filled ?? throw new ArgumentNullException(nameof(filled));

    public ImmutableArray<JoinedAllocation> Find(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var graph = validated.Graph;
        var instructions = graph.MethodBody.Instructions;
        var joins = ImmutableArray.CreateBuilder<JoinedAllocation>();
        foreach (var block in graph.Blocks)
        {
            if (!graph.ReachableBlocks.Contains(block.Index) || validated.EntryStacks[block.Index].IsEmpty) continue;
            var paths = graph.Predecessors[block.Index].Where(graph.ReachableBlocks.Contains).ToArray();
            if (paths.Length < 2) continue;
            var fresh = paths.Where(path => EndsWithNewObject(graph.GetBlock(path))).ToArray();
            if (fresh is not [var only]) continue;
            joins.Add(new(
                CilInstructionIndex.Of(instructions, graph.GetBlock(only).Terminator),
                CilInstructionIndex.Of(instructions, block.Instructions[0])));
        }
        return joins.ToImmutable();
    }

    // The block's last value is the object, whose fields may have been stored to in the block.
    private bool EndsWithNewObject(BasicBlock block)
    {
        var values = block.Instructions.Where(static instruction => instruction.Operation is not (CilOperation.Nop or CilOperation.Branch)).ToArray();
        return values.Length > 0 && _objects.Read(values[_filled.Find(values, values.Length - 1)]) is not null;
    }
}
