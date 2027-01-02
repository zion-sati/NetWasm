// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// The rest of an iteration is its step and its test when it only works out numbers and stores them in locals. The step may
// not touch what the loads read or write. The test stores nothing, and leaves the stack as it found it, since the loop's
// jump, which lands on it, runs again.
internal sealed class LoopTailReader : ILoopTailReader
{
    // The rest is copied for each rare block.
    internal const int MaximumLength = 32;

    public bool CanRunAheadOf(MethodBranchLayout layout, RoslynLoop loop, int rest, ImmutableArray<LocalFieldLoad> loads)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var (_, condition, end) = loop;
        // A loop that goes back always is not left behind its closing branch.
        if (rest > condition || end - rest > MaximumLength || layout.Instructions[end].Operation == CilOperation.Branch) return false;
        var depth = 0;
        for (var index = rest; index <= end; index++)
        {
            var instruction = layout.Instructions[index];
            if (index != rest && index != condition && layout.Landings.Contains(instruction.Offset) ||
                index < end && !(index < condition && Steps(instruction, loads) || WorksOut(instruction, loads)))
            {
                return false;
            }
            if (index < condition) continue;
            if ((CilStackEffects.Of(instruction) ?? CilStackEffects.OfControlTransfer(instruction)) is not var (pops, pushes)) return false;
            depth += pushes - pops;
        }
        return depth == 0;
    }

    private static bool Steps(CilInstruction instruction, ImmutableArray<LocalFieldLoad> loads) =>
        instruction.Operation == CilOperation.StoreArgument || instruction.Operation == CilOperation.StoreLocal && IsApart(instruction, loads);

    private static bool WorksOut(CilInstruction instruction, ImmutableArray<LocalFieldLoad> loads) => instruction.Operation switch
    {
        CilOperation.LoadLocal => IsApart(instruction, loads),
        CilOperation.Nop or CilOperation.LoadArgument or CilOperation.LoadInt32 or CilOperation.LoadInt64 or CilOperation.LoadArrayLength or
            CilOperation.ConvertInt32 or CilOperation.Add or CilOperation.Subtract or CilOperation.Duplicate => true,
        _ => false,
    };

    private static bool IsApart(CilInstruction instruction, ImmutableArray<LocalFieldLoad> loads) =>
        instruction.Operand is CilOperand.Index { Value: var local } && loads.All(load => load.Local != local && load.Variable != local);
}
