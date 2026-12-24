// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IStackValueConsumerFinder
{
    // The instruction in the producer's block that pops the value it pushed,
    // or null when something reads it first or an instruction is not followed.
    // Instructions at the offsets in entries start blocks. A value the producer
    // pushed beneath others it pushed, as dup's first copy, has those above it.
    int? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0);
}

internal sealed class StackValueConsumerFinder(IStackEffectResolver effects) : IStackValueConsumerFinder
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    public int? Find(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer, int above = 0)
    {
        // Values pushed above the producer's. A body ends in a branch, return or
        // throw, whose stack effects are not followed, so the walk stops within it.
        for (var index = producer + 1; ; index++)
        {
            if (entries.Contains(instructions[index].Offset) ||
                _effects.Resolve(instructions[index]) is not var (pops, pushes) || pops > above + 1)
            {
                return null;
            }
            if (pops == above + 1)
            {
                return index;
            }
            // The value also leaves on the branch, to be taken elsewhere.
            if (instructions[index].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse)
            {
                return null;
            }
            above += pushes - pops;
        }
    }
}
