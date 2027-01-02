// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IRangeInstructionStepper
{
    // What one instruction that is not a branch does to the slots and the stack.
    void Step(CilInstruction instruction, RangeSlotsBuilder slots, ImmutableList<RangeValue>.Builder stack,
        ValidatedControlFlowGraph controlFlow, RangeSlotPlan plan);
}
