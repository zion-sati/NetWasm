// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

// A copy drops what it reads, as reuse keeps that in the field's local. It goes with the instruction before the loop, so
// that the branches back to the loop's first instruction go past it. The loop pushes as much itself, so the stack gets no
// deeper.
internal sealed class LoopEntryReadWriter : ILoopEntryReadWriter
{
    public LoopEntryReads Write(FieldLoadPlan plan, IReadOnlyDictionary<int, int> reads)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(reads);
        var instructions = plan.Body.Instructions;
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var moved = new Dictionary<int, int>();
        var added = 0;
        foreach (var (start, read) in reads.OrderBy(static pair => pair.Key))
        {
            // A slot's field is read off the slot load just ahead of the read.
            var first = plan.Reads[read].Key.Owner is null ? read : read - 1;
            var copies = instructions[first..(read + 1)].Select(static copied => new CilInstruction(0, 1, copied.Operation, copied.Operand))
                .Append(new(0, 1, CilOperation.Pop, new CilOperand.None())).ToArray();
            replacements[start - 1].AddRange(copies);
            added += copies.Length;
            moved.Add(start, read + added);
        }
        return new(RenumberedInstructions.Splice(plan.Body, replacements), moved);
    }
}
