// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// Leaving a protected block empties the stack.
internal sealed class LeaveStackEffectRule : IInstructionStackEffectRule
{
    public InstructionStackEffect? Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) =>
        instruction.OpCode == OpCodes.Leave || instruction.OpCode == OpCodes.Leave_S ? new(stack.Count, []) : null;
}
