// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A leave out of a region becomes a branch unless it still leaves another one; validation requires an empty stack at a
// leave, so the branch moves no values. The handler, which nothing enters any more, becomes nops.
internal sealed class ExceptionRegionRemover : IExceptionRegionRemover
{
    public CilMethodBody Remove(CilMethodBody body, IReadOnlyCollection<CilExceptionRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(regions);
        var removed = regions.ToHashSet();
        var ranges = body.ExceptionRegions.SelectMany(region => Ranges(region, removed.Contains(region))).OrderBy(static range => range.Start).ToArray();
        // The ranges the instruction is in, kept from one to the next: no instruction is compared with every region.
        var around = new List<CodeRange>();
        var next = 0;
        var cleared = new HashSet<int>();
        var instructions = body.Instructions.ToArray();
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            for (; next < ranges.Length && ranges[next].Start <= instruction.Offset; next++) around.Add(ranges[next]);
            around.RemoveAll(range => range.End <= instruction.Offset);
            if (around.Any(static range => range is { IsHandler: true, IsRemoved: true }))
            {
                cleared.Add(instruction.Offset);
                // Nothing runs a handler removed, but a body may not end in a nop.
                instructions[index] = index == instructions.Length - 1
                    ? instruction with { Operation = CilOperation.Branch, Operand = new CilOperand.BranchTarget(instruction.Offset) }
                    : instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
                continue;
            }
            if (instruction is not { Operation: CilOperation.Leave, Operand: CilOperand.BranchTarget { Offset: var target } }) continue;
            var left = around.Where(range => !range.Holds(target)).ToArray();
            if (left.Length != 0 && left.All(static range => range.IsRemoved)) instructions[index] = instruction with { Operation = CilOperation.Branch };
        }
        return body with
        {
            Instructions = [.. instructions],
            ExceptionRegions = [.. body.ExceptionRegions.Where(region => !removed.Contains(region) && !cleared.Contains(region.TryOffset))],
        };
    }

    private static CodeRange[] Ranges(CilExceptionRegion region, bool removed) =>
    [
        new(region.TryOffset, region.TryOffset + region.TryLength, false, removed),
        new(region.HandlerOffset, region.HandlerOffset + region.HandlerLength, true, removed),
    ];

    private readonly record struct CodeRange(int Start, int End, bool IsHandler, bool IsRemoved)
    {
        public bool Holds(int offset) => offset >= Start && offset < End;
    }
}
