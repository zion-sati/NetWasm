// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;

// An instruction of a loop's one path back to its start. A conditional branch either Exits, when the way the path does not take
// never comes back, or skips the rest of the path to the start. Taken: that other way is the branch taken.
internal readonly record struct LoopStep(CilInstruction Instruction, bool Exits = false, bool Taken = false)
{
    public bool Tests => Instruction.Operand is CilOperand.BranchTarget;
}
