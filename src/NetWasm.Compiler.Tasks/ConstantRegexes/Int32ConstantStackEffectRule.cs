// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class Int32ConstantStackEffectRule(IInt32OperandReader operands) : IInstructionStackEffectRule
{
    private readonly IInt32OperandReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));

    public InstructionStackEffect? Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) =>
        Constant(code, instruction) is { } constant ? new(0, [constant]) : null;

    private int? Constant(MethodCode code, RawCilInstruction instruction)
    {
        var operation = instruction.OpCode;
        if (operation == OpCodes.Ldc_I4)
            return _operands.Read(code, instruction);
        if (operation == OpCodes.Ldc_I4_S)
            return (sbyte)code.Bytes[instruction.Offset + operation.Size];
        // ldc.i4.m1 to ldc.i4.8 have consecutive opcodes.
        var number = operation.Value - OpCodes.Ldc_I4_0.Value;
        return number is >= -1 and <= 8 ? number : null;
    }
}
