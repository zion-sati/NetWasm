// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// What a vector loop evaluates once although its loop does in every iteration: Bound before the iterations are counted, Tests
// once enough are known to be left. Their stores define Locals, which follow the method's own. A branch to Failure gives the
// loop back to its own code.
internal sealed record LoopPreparation(ImmutableArray<CilInstruction> Bound, ImmutableArray<CilInstruction> Tests, ImmutableArray<CliTypeIdentity> Locals)
{
    public static CilOperand.BranchTarget Failure { get; } = RenumberedInstructions.Local(int.MaxValue - 3);

    public static LoopPreparation None { get; } = new([], [], []);
}
