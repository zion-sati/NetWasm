// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

internal sealed class PathEndFinder : IPathEndFinder
{
    public int? Find(CilMethodBody body, int first, int last, int limit)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        indices.TryAdd(instructions[^1].NextOffset, instructions.Length);
        // The last branch to each instruction.
        var branches = new Dictionary<int, int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget target) branches[indices[target.Offset]] = index;
        }
        var end = last + 1;
        for (var index = first; index < end || FallsIntoRegion(index); index++)
        {
            if (index < end && branches.TryGetValue(index, out var branch)) end = Math.Max(end, branch + 1);
            foreach (var region in body.ExceptionRegions)
            {
                foreach (var (start, stop) in Parts(region, indices))
                {
                    if (start == index && start != first) end = Math.Max(end, Parts(region, indices).Max(static part => part.Stop));
                }
            }
            if (end > limit) return null;
        }
        // A part of a region that the run starts in holds all of it.
        return body.ExceptionRegions.SelectMany(region => Parts(region, indices))
            .Any(part => part.Start <= first && first < part.Stop && part.Stop < end) ? null : end;

        // A copy of the run goes on with a branch, and none enters a region, so the region the run falls into is in it.
        bool FallsIntoRegion(int index) => index == end && index < instructions.Length &&
            ControlTransfers.FallsThrough(instructions[index - 1]) && body.ExceptionRegions.Any(region => indices[region.TryOffset] == index);
    }

    private static IEnumerable<(int Start, int Stop)> Parts(CilExceptionRegion region, Dictionary<int, int> indices)
    {
        yield return (indices[region.TryOffset], indices[region.TryOffset + region.TryLength]);
        yield return (indices[region.FilterOffset ?? region.HandlerOffset], indices[region.HandlerOffset + region.HandlerLength]);
    }
}
