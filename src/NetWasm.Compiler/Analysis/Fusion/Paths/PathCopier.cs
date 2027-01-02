// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// The copy stands where the path branched to the join.
internal sealed class PathCopier(IReturnTailReader returnTails) : IPathCopier
{
    private readonly IReturnTailReader _returnTails = returnTails ?? throw new ArgumentNullException(nameof(returnTails));

    public CilMethodBody Copy(CilMethodBody body, JoinedAllocation allocation, int end, ImmutableArray<int> own)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var (from, join) = allocation;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        List<CilInstruction> path = instructions[from].Operation == CilOperation.Branch ? [] : [instructions[from]];
        var lead = path.Count;
        for (var index = join; index < end; index++)
        {
            var instruction = instructions[index];
            path.Add(instruction with
            {
                SequencePointOffset = instruction.LineOffset,
                Operand = instruction.Operand switch
                {
                    CilOperand.BranchTarget target when indices[target.Offset] is var aim && aim >= join && aim < end =>
                        RenumberedInstructions.Local(lead + aim - join),
                    CilOperand.Index { Value: var local }
                        when instruction.Operation is CilOperation.LoadLocal or CilOperation.StoreLocal && own.IndexOf(local) is >= 0 and var place =>
                        new CilOperand.Index(body.Locals.Length + place),
                    var operand => operand,
                },
            });
        }
        if (ControlTransfers.FallsThrough(instructions[end - 1]))
        {
            var returns = _returnTails.Read(instructions, end);
            path.AddRange(returns.IsEmpty
                ? [instructions[end - 1] with { Operation = CilOperation.Branch, Operand = new CilOperand.BranchTarget(instructions[end].Offset) }]
                : returns);
        }
        var spliced = RenumberedInstructions.Splice(body,
            [.. instructions.Select((instruction, index) => index == from ? path : new List<CilInstruction> { instruction })]);
        return spliced with
        {
            Locals = body.Locals.AddRange(own.Select(local => body.Locals[local])),
            LocalSignatureTypes = body.LocalSignatureTypes.AddRange(own.Select(local => body.LocalSignatureTypes[local])),
            ExceptionRegions = [.. body.ExceptionRegions.Zip(spliced.ExceptionRegions).SelectMany(region =>
                indices[region.First.TryOffset] >= join && indices[region.First.TryOffset] < end
                    ? new[] { region.Second, Moved(region.First, offset => from + lead + indices.GetValueOrDefault(offset, instructions.Length) - join) }
                    : [region.Second])],
        };
    }

    private static CilExceptionRegion Moved(CilExceptionRegion region, Func<int, int> move) => region with
    {
        TryOffset = move(region.TryOffset),
        TryLength = move(region.TryOffset + region.TryLength) - move(region.TryOffset),
        HandlerOffset = move(region.HandlerOffset),
        HandlerLength = move(region.HandlerOffset + region.HandlerLength) - move(region.HandlerOffset),
        FilterOffset = region.FilterOffset is { } filter ? move(filter) : null,
    };
}
