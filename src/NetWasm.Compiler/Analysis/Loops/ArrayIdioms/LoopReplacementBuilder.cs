// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class LoopReplacementBuilder : ILoopReplacementBuilder
{
    private readonly ISingleEntryChecker _singleEntry;

    public LoopReplacementBuilder(ISingleEntryChecker singleEntry)
    {
        _singleEntry = singleEntry ?? throw new ArgumentNullException(nameof(singleEntry));
    }

    public IReadOnlyList<LoopReplacement> Build(
        ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, int> entries,
        int jump,
        int condition,
        IdiomCall call)
    {
        if (!_singleEntry.Check(instructions, entries, condition, call.Branch))
        {
            return [new LoopReplacement(jump, [.. call.Instructions, instructions[jump]])];
        }
        // if (j >= end) leave; the body then runs once and carries on past the loop.
        var replacements = new List<LoopReplacement>
        {
            new(jump,
            [
                .. call.Instructions, ArrayLoopInstructions.Copy(instructions[condition]), .. call.End.Select(ArrayLoopInstructions.Copy),
                new CilInstruction(0, 1, CilOperation.BranchIfGreaterThanOrEqualSigned,
                    new CilOperand.BranchTarget(instructions[call.Branch].NextOffset)),
            ]),
        };
        for (var removed = condition; removed <= call.Branch; removed++) replacements.Add(new LoopReplacement(removed, []));
        return replacements;
    }
}
