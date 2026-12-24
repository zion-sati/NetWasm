// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A rewrite that inserts instructions renumbers the body. Branches, switches and
// protected regions follow each original offset to where its replacement starts.
internal static class RenumberedInstructions
{
    public static CilOperand Operand(CilOperand operand, IReadOnlyDictionary<int, int> starts) =>
        operand is CilOperand.BranchTarget target ? new CilOperand.BranchTarget(starts[target.Offset]) : operand;

    public static CilExceptionRegion Region(CilExceptionRegion region, IReadOnlyDictionary<int, int> starts)
    {
        var tryStart = starts[region.TryOffset];
        var tryEnd = starts[region.TryOffset + region.TryLength];
        var handlerStart = starts[region.HandlerOffset];
        var handlerEnd = starts[region.HandlerOffset + region.HandlerLength];
        return region with
        {
            TryOffset = tryStart,
            TryLength = tryEnd - tryStart,
            HandlerOffset = handlerStart,
            HandlerLength = handlerEnd - handlerStart,
            FilterOffset = region.FilterOffset is { } filter
                ? starts[filter]
                : null,
        };
    }

    // A branch from one replacement list to the instruction at index in the same
    // list, which has no original offset.
    public static CilOperand.BranchTarget Local(int index) => new(-(index + 1));

    // The body with each instruction replaced by its list of replacements, in
    // order, numbered from 0, after the entry instructions, which run once: a
    // branch to the first instruction lands after them.
    public static CilMethodBody Splice(
        CilMethodBody body,
        List<CilInstruction>[] replacements,
        IReadOnlyList<CilInstruction>? entry = null)
    {
        entry ??= [];
        var starts = new Dictionary<int, int>();
        var count = entry.Count;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            starts.Add(body.Instructions[index].Offset, count);
            count += replacements[index].Count;
        }
        starts.Add(body.Instructions[^1].NextOffset, count);
        var rewritten = ImmutableArray.CreateBuilder<CilInstruction>(count);
        foreach (var instruction in entry)
        {
            rewritten.Add(new CilInstruction(rewritten.Count, rewritten.Count + 1, instruction.Operation, instruction.Operand)
            {
                OriginalOffset = body.Instructions[0].SourceOffset,
                CallSite = instruction.CallSite,
                InlinedFrom = instruction.InlinedFrom,
                Suspends = instruction.Suspends,
            });
        }
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var source = body.Instructions[index].SourceOffset;
            // What an instruction becomes reports its line, as it keeps where it came from.
            var line = body.Instructions[index].SequencePointOffset;
            var listStart = rewritten.Count;
            foreach (var instruction in replacements[index])
            {
                rewritten.Add(new CilInstruction(rewritten.Count, rewritten.Count + 1, instruction.Operation,
                    instruction.Operand is CilOperand.BranchTarget { Offset: < 0 and var local }
                        ? new CilOperand.BranchTarget(listStart - local - 1)
                        : Operand(instruction.Operand, starts))
                {
                    OriginalOffset = source,
                    SequencePointOffset = instruction.SequencePointOffset ?? line,
                    CallSite = instruction.CallSite,
                    InlinedFrom = instruction.InlinedFrom,
                    Suspends = instruction.Suspends,
                });
            }
        }
        return body with
        {
            Instructions = rewritten.MoveToImmutable(),
            ExceptionRegions = [.. body.ExceptionRegions.Select(region => Region(region, starts))],
        };
    }
}
