// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ReplacedInstructionSplicer : IReplacedInstructionSplicer
{
    public CilMethodBody Splice(
        CilMethodBody body, IReadOnlyDictionary<int, ImmutableArray<(CilOperation Operation, CilOperand Operand)>> replaced)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(replaced);
        var starts = new Dictionary<int, int>();
        var count = 0;
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            starts.Add(body.Instructions[index].Offset, count);
            count += replaced.TryGetValue(index, out var replacement) ? replacement.Length : 1;
        }
        starts.Add(body.Instructions[^1].NextOffset, count);

        var rewritten = ImmutableArray.CreateBuilder<CilInstruction>(count);
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            var instruction = body.Instructions[index];
            var kept = !replaced.TryGetValue(index, out var code);
            foreach (var (operation, operand) in kept ? [(instruction.Operation, instruction.Operand)] : code)
            {
                rewritten.Add(new CilInstruction(rewritten.Count, rewritten.Count + 1, operation,
                    RenumberedInstructions.Operand(operand, starts))
                {
                    OriginalOffset = instruction.SourceOffset,
                    SequencePointOffset = instruction.SequencePointOffset,
                    CallSite = kept ? instruction.CallSite : 0,
                    InlinedFrom = instruction.InlinedFrom,
                    Suspends = kept && instruction.Suspends,
                });
            }
        }
        return body with
        {
            Instructions = rewritten.MoveToImmutable(),
            ExceptionRegions = [.. body.ExceptionRegions.Select(region => RenumberedInstructions.Region(region, starts))],
        };
    }
}
