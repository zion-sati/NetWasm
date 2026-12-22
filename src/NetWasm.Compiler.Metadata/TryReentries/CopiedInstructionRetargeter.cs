// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

// A leave goes to the instruction itself: one that enters a try is invalid, and keeps its target for validation to refuse.
internal sealed class CopiedInstructionRetargeter(ITryTransferTargetResolver transfers) : ICopiedInstructionRetargeter
{
    private readonly ITryTransferTargetResolver _transfers = transfers ?? throw new ArgumentNullException(nameof(transfers));

    public LoweredInstruction Retarget(CilInstruction instruction, TryEntryPlan plan, TryEntryPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return new(instruction.Operation, instruction.Operand is CilOperand.BranchTarget { Offset: var target }
            ? new CilOperand.BranchTarget(instruction.Operation == CilOperation.Leave
                ? placement.Starts[target]
                : _transfers.Resolve(plan, placement, new(instruction.Offset, instruction.Offset + 1), target))
            : instruction.Operand, instruction.CallSite);
    }
}
