// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.RepeatedTests;

// The orders of a branch's operands, or of its one operand and zero, that take it. Unsigned: compared without a sign; an
// equality reads the same either way.
internal readonly record struct BranchOrder(ValueOrder Taken, bool Unsigned)
{
    // The orders that fall through.
    public ValueOrder NotTaken => (ValueOrder.Below | ValueOrder.Same | ValueOrder.Above) & ~Taken;

    public bool IsEquality => Taken is ValueOrder.Same or (ValueOrder.Below | ValueOrder.Above);
}
