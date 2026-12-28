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
    private static readonly Comparer<CilInstruction> ByOffset =
        Comparer<CilInstruction>.Create(static (one, other) => one.Offset.CompareTo(other.Offset));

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

    // A copy to put in another instruction's place, which is still the call it was, inlined through the same methods, at the
    // line it was at. An instruction the rewrite made itself has no line to keep.
    public static CilInstruction Copy(CilInstruction instruction, CilOperand operand) =>
        new(0, 1, instruction.Operation, operand)
        {
            SequencePointOffset = instruction.LineOffset,
            CallSite = instruction.CallSite,
            InlinedFrom = instruction.InlinedFrom,
        };

    // A branch from one replacement list to the instruction at index in the same
    // list, which has no original offset.
    public static CilOperand.BranchTarget Local(int index) => new(-(index + 1));

    // The body with each instruction replaced by its list of replacements, in
    // order, numbered from 0, after the entry instructions, which run once: a
    // branch to the first instruction lands after them. A branch to code that
    // went lands on what follows it, but a protected block is only entered from
    // the code ahead of it, so there a nop stays to branch to.
    public static CilMethodBody Splice(
        CilMethodBody body,
        List<CilInstruction>[] replacements,
        IReadOnlyList<CilInstruction>? entry = null)
    {
        entry ??= [];
        if (!body.ExceptionRegions.IsEmpty) replacements = KeepPlacesAheadOfProtectedBlocks(body, replacements);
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
                SequencePointOffset = instruction.SequencePointOffset ?? LineInBody(body, instruction),
                CallSite = instruction.CallSite,
                InlinedFrom = instruction.InlinedFrom,
                Suspends = instruction.Suspends,
            });
        }
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var source = body.Instructions[index].SourceOffset;
            // What an instruction becomes reports its line, as it keeps where it came from. One of the body's own that is
            // put in another's place reports the line it had where it was.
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
                    SequencePointOffset = instruction.SequencePointOffset ??
                        (ReferenceEquals(instruction, body.Instructions[index]) ? null : LineInBody(body, instruction) ?? line),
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

    // The line of one of the body's own instructions, or null for one the rewrite made.
    private static int? LineInBody(CilMethodBody body, CilInstruction instruction)
    {
        var place = body.Instructions.BinarySearch(instruction, ByOffset);
        return place >= 0 && ReferenceEquals(instruction, body.Instructions[place]) ? instruction.LineOffset : null;
    }

    private static List<CilInstruction>[] KeepPlacesAheadOfProtectedBlocks(CilMethodBody body, List<CilInstruction>[] replacements)
    {
        var protectedStarts = body.ExceptionRegions.Select(static region => region.TryOffset).ToHashSet();
        var targets = body.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset).ToHashSet();
        var kept = replacements;
        var branchedTo = false;
        for (var index = 0; index + 1 < replacements.Length; index++)
        {
            // Whether a branch goes to this instruction or to code just ahead of it, all of which went.
            branchedTo = replacements[index].Count == 0 && (branchedTo || targets.Contains(body.Instructions[index].Offset));
            if (!branchedTo || !protectedStarts.Contains(body.Instructions[index + 1].Offset)) continue;
            if (ReferenceEquals(kept, replacements)) kept = [.. replacements];
            kept[index] = [new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None())];
        }
        return kept;
    }
}
