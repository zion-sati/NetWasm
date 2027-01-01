// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class BranchEntryChecker : IBranchEntryChecker
{
    public bool IsEntered(ImmutableArray<CilInstruction> instructions, int first, int last)
    {
        var (from, to) = (instructions[first].Offset, instructions[last].Offset);
        return instructions.Any(instruction => instruction.Operand switch
        {
            CilOperand.BranchTarget target => IsBetween(target.Offset),
            CilOperand.SwitchTargets targets => targets.Offsets.Any(IsBetween),
            _ => false,
        });

        bool IsBetween(int offset) => from <= offset && offset <= to;
    }
}
