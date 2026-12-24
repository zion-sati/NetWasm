// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IUniqueExitBlockFinder
{
    // The one block every way out of the loop goes to, when nothing is on the stack there or at the loop's header.
    int? Find(LoopMethod method, StackDictionary entryStacks, NaturalLoop loop);
}

internal sealed class UniqueExitBlockFinder : IUniqueExitBlockFinder
{
    // The one block every way out of the loop goes to, when nothing is on the stack there or at the header.
    public int? Find(LoopMethod method, StackDictionary entryStacks, NaturalLoop loop)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(entryStacks);
        ArgumentNullException.ThrowIfNull(loop);
        var exits = loop.Blocks.SelectMany(block => method.Graph.Successors[block])
            .Where(successor => !loop.Blocks.Contains(successor))
            .Distinct()
            .Take(2)
            .ToList();
        var instructions = method.Body.Instructions;
        return exits is [var exit] && entryStacks[instructions[method.BlockStarts[exit]].Offset].IsEmpty &&
            entryStacks[instructions[method.BlockStarts[loop.Header]].Offset].IsEmpty ? exit : null;
    }
}
