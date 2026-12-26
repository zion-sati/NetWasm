// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

internal sealed class StringConstantStackEffectRule(IInt32OperandReader operands) : IInstructionStackEffectRule
{
    private readonly IInt32OperandReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));

    public InstructionStackEffect? Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack) =>
        instruction.OpCode == OpCodes.Ldstr
            ? new(0, [code.Metadata.GetUserString((UserStringHandle)MetadataTokens.Handle(_operands.Read(code, instruction)))])
            : null;
}
