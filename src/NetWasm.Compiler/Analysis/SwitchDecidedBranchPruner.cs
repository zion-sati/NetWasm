// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ISwitchDecidedBranchPruner
{
    // The body to read for what it does under the project's feature switches; never one to emit.
    CilMethodBody Prune(CilMethodBody body);
}

// A body read past the branches its folded feature switches decide, for rules that recognize a callee by its shape
// (an SR member returning its key or its text, SR.Format forwarding to string.Format unless keys are used). A static,
// parameterless Boolean call whose value the switches select, followed past nops by a branch on that value, either
// jumps forward, dropping every instruction from the call to the target, or falls through, dropping the call and the
// branch. A range goes only where no branch from outside it lands in it, and a body with exception regions is read as
// it is. The instructions left keep their offsets, so their branches still name their targets.
internal sealed class SwitchDecidedBranchPruner(
    IBranchLandingReader landings,
    IRangeEntryChecker entries,
    IDecidedBranchFinder decided) : ISwitchDecidedBranchPruner
{
    private readonly IBranchLandingReader _landings = landings ?? throw new ArgumentNullException(nameof(landings));
    private readonly IRangeEntryChecker _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IDecidedBranchFinder _decided = decided ?? throw new ArgumentNullException(nameof(decided));

    public CilMethodBody Prune(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        if (!body.ExceptionRegions.IsEmpty)
        {
            return body;
        }

        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indices[instructions[index].Offset] = index;
        }
        var landed = _landings.Read(instructions, indices);

        var kept = ImmutableArray.CreateBuilder<CilInstruction>(instructions.Length);
        var position = 0;
        while (position < instructions.Length)
        {
            if (_decided.Find(instructions, indices, position) is { } end && !_entries.IsEnteredFromOutside(landed, position, end))
            {
                position = end;
                continue;
            }
            kept.Add(instructions[position]);
            position++;
        }
        return kept.Count == instructions.Length ? body : body with { Instructions = kept.ToImmutable() };
    }
}
