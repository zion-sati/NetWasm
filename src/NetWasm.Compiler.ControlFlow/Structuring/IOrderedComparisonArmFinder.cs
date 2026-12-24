// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Finds the arm a block's floating-point ordering comparison holds on.
internal interface IOrderedComparisonArmFinder
{
    // Whether the block's true arm, the one its branch takes, is where its ordering comparison holds; null when the
    // block does not end in a branch on a floating-point ordering comparison.
    bool? HoldsOnTrueArm(ValidatedControlFlowGraph validated, BasicBlock block);
}
