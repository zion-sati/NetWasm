// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// One fold of a guarded loop, a vector of partial results at a time: Begin before the vector loop, Fold in it, and after it
// Test, which branches to Restart when an iteration may have thrown, and End, which alone changes the fold's local. The End of
// one fold follows the Test of every other.
internal sealed record LaneFoldCode(
    ImmutableArray<CilInstruction> Begin,
    ImmutableArray<CilInstruction> Fold,
    ImmutableArray<CilInstruction> Test,
    ImmutableArray<CilInstruction> End)
{
    public static CilOperand.BranchTarget Restart { get; } = RenumberedInstructions.Local(int.MaxValue - 2);
}
