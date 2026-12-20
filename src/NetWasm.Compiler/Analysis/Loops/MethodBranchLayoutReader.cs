// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Reads a body's branches and blocks in passes linear in its instructions and blocks.
internal sealed class MethodBranchLayoutReader : IMethodBranchLayoutReader
{
    public MethodBranchLayout Read(CilMethodBody body)
    {
        var instructions = body.Instructions;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        int[] targets = [.. instructions.Select(instruction => instruction.Operand is CilOperand.BranchTarget { Offset: var offset } &&
            indices.TryGetValue(offset, out var target) ? target : -1)];
        var landings = instructions
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset)
            .Concat(body.ExceptionRegions.SelectMany(static region => (int?[])
                [region.TryOffset, region.TryOffset + region.TryLength, region.HandlerOffset,
                    region.HandlerOffset + region.HandlerLength, region.FilterOffset]).OfType<int>())
            .ToHashSet();
        var landedBefore = new int[instructions.Length + 1];
        for (var index = 0; index < instructions.Length; index++)
        {
            landedBefore[index + 1] = landedBefore[index] + (landings.Contains(instructions[index].Offset) ? 1 : 0);
        }
        var stops = new int[instructions.Length + 1];
        stops[instructions.Length] = instructions.Length;
        for (var index = instructions.Length - 1; index >= 0; index--)
        {
            stops[index] = instructions[index].Operation is CilOperation.Return or CilOperation.Throw or CilOperation.Leave
                ? index
                : stops[index + 1];
        }
        return new(instructions, indices, targets, LoopEntries.BranchSources(instructions, indices), landings, landedBefore,
            InnermostBlocks(body), stops);
    }

    // The innermost protected block, filter or handler of each instruction, in one sweep over the blocks ordered by
    // start and, for blocks that start together, outermost first: blocks nest, so the open ones form a stack.
    private static (int Start, int End)[] InnermostBlocks(CilMethodBody body)
    {
        var blocks = body.ExceptionRegions
            .SelectMany(static region => (IEnumerable<(int Start, int End)>)(region.FilterOffset is { } filter
                ? [(region.TryOffset, region.TryOffset + region.TryLength), (filter, region.HandlerOffset),
                    (region.HandlerOffset, region.HandlerOffset + region.HandlerLength)]
                : [(region.TryOffset, region.TryOffset + region.TryLength),
                    (region.HandlerOffset, region.HandlerOffset + region.HandlerLength)]))
            .Distinct()
            .OrderBy(static block => block.Start)
            .ThenByDescending(static block => block.End)
            .ToArray();
        var innermost = new (int Start, int End)[body.Instructions.Length];
        var open = new Stack<(int Start, int End)>();
        var next = 0;
        for (var index = 0; index < innermost.Length; index++)
        {
            var offset = body.Instructions[index].Offset;
            for (; next < blocks.Length && blocks[next].Start <= offset; next++)
            {
                while (open.TryPeek(out var top) && top.End <= blocks[next].Start) open.Pop();
                open.Push(blocks[next]);
            }
            while (open.TryPeek(out var top) && top.End <= offset) open.Pop();
            innermost[index] = open.TryPeek(out var block) ? block : (-1, -1);
        }
        return innermost;
    }
}
