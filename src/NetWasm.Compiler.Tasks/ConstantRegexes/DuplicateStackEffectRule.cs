// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class DuplicateStackEffectRule : IInstructionStackEffectRule
{
    public InstructionStackEffect? Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) =>
        instruction.OpCode == OpCodes.Dup ? new(0, [stack.Peek()]) : null;
}
