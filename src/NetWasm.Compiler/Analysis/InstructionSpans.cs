// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The instructions [First, Last] become Replacement. A replacement that reads its condition from a new int32
// local refers to it as ConditionLocal, the first index past the method's own locals; the splice gives each its
// own.
internal sealed record InstructionSpan(int First, int Last, ImmutableArray<CilInstruction> Replacement, bool UsesConditionLocal = false);

// The positions of a body's instructions, and the splice that replaces spans of them and renumbers the rest.
internal static class InstructionSpans
{
    internal static Dictionary<int, int> Indices(CilMethodBody body)
    {
        var indices = new Dictionary<int, int>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            indices.Add(body.Instructions[index].Offset, index);
        }
        return indices;
    }

    // Whether control can enter [start, end) other than by falling into its first instruction.
    internal static bool Entered(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> entries, int start, int end)
    {
        for (var index = start; index < end; index++)
        {
            if (entries.GetValueOrDefault(instructions[index].Offset) != 0)
            {
                return true;
            }
        }
        return false;
    }

    internal static CilInstruction Synthetic(CilInstruction source, CilOperation operation, CilOperand operand) =>
        new(source.Offset, source.NextOffset, operation, operand) { OriginalOffset = source.SourceOffset };

    // Each span's instructions become its replacement; every instruction is renumbered by its position, and branches,
    // exception regions and source offsets keep pointing at what they pointed at. A branch to an offset inside a span
    // lands on the replacement's copy of that instruction.
    internal static CilMethodBody Splice(CilMethodBody body, List<InstructionSpan> spans)
    {
        var instructions = body.Instructions;
        var starts = new Dictionary<int, int>();
        var rewritten = new List<CilInstruction>();
        var locals = body.Locals.ToBuilder();
        var localTypes = body.LocalSignatureTypes.ToBuilder();
        var conditionLocal = body.Locals.Length;
        var next = 0;
        foreach (var span in spans)
        {
            for (; next < span.First; next++)
            {
                starts.Add(instructions[next].Offset, rewritten.Count);
                rewritten.Add(instructions[next]);
            }
            starts.Add(instructions[span.First].Offset, rewritten.Count);
            var local = locals.Count;
            if (span.UsesConditionLocal)
            {
                locals.Add(CliValueKind.I4);
                localTypes.Add(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
            }
            foreach (var instruction in span.Replacement)
            {
                // A replacement may branch to an instruction it copies, which keeps its offset.
                starts.TryAdd(instruction.Offset, rewritten.Count);
                rewritten.Add(span.UsesConditionLocal &&
                    instruction is { Operation: CilOperation.StoreLocal or CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var index } } &&
                    index == conditionLocal
                        ? instruction with { Operand = new CilOperand.Index(local) }
                        : instruction);
            }
            next = span.Last + 1;
        }
        for (; next < instructions.Length; next++)
        {
            starts.Add(instructions[next].Offset, rewritten.Count);
            rewritten.Add(instructions[next]);
        }
        starts.Add(instructions[^1].NextOffset, rewritten.Count);
        int Start(int offset) => starts[offset];
        return body with
        {
            Instructions = [.. rewritten.Select((instruction, index) => instruction with
            {
                Offset = index,
                NextOffset = index + 1,
                OriginalOffset = instruction.SourceOffset,
                Operand = instruction.Operand is CilOperand.BranchTarget target
                    ? new CilOperand.BranchTarget(Start(target.Offset))
                    : instruction.Operand,
            })],
            Locals = locals.ToImmutable(),
            LocalSignatureTypes = localTypes.ToImmutable(),
            // Two values and a condition, or two conditions, can sit above what the span found on the stack.
            MaxStack = checked(body.MaxStack + 2),
            ExceptionRegions = [.. body.ExceptionRegions.Select(region => region with
            {
                TryOffset = Start(region.TryOffset),
                TryLength = Start(region.TryOffset + region.TryLength) - Start(region.TryOffset),
                HandlerOffset = Start(region.HandlerOffset),
                HandlerLength = Start(region.HandlerOffset + region.HandlerLength) - Start(region.HandlerOffset),
                FilterOffset = region.FilterOffset is { } filter ? Start(filter) : null,
            })],
        };
    }
}
