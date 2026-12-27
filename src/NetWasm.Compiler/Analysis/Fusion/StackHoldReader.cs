// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Follows the block from the producer until something pops the value. A return or a throw leaves nothing waiting, and a
// branch that takes the value itself counts as one it waits across: its reader finds no use for it there.
internal sealed class StackHoldReader(IStackEffectResolver effects) : IStackHoldReader
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    public bool OutlivesBlock(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int producer)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var above = 0;
        for (var index = producer + 1; ; index++)
        {
            var instruction = instructions[index];
            if (entries.Contains(instruction.Offset)) return true;
            if (_effects.Resolve(instruction) is not var (pops, pushes)) return instruction.Operand is CilOperand.BranchTarget;
            if (pops > above) return false;
            if (instruction.Operand is CilOperand.BranchTarget) return true;
            above += pushes - pops;
        }
    }
}
