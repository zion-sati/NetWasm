// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Emit;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// A call takes its arguments, its receiver unless it makes one, and the pointer it calls through; what it returns is not a
// constant.
internal sealed class CallStackEffectRule(IInt32OperandReader operands, ICallStackEffectReader calls) : IInstructionStackEffectRule
{
    private readonly IInt32OperandReader _operands = operands ?? throw new ArgumentNullException(nameof(operands));
    private readonly ICallStackEffectReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public InstructionStackEffect? Read(MethodCode code, RawCilInstruction instruction, ConstantStack stack)
    {
        if (instruction.OpCode.FlowControl != FlowControl.Call)
            return null;
        var call = _calls.Read(code.Metadata, MetadataTokens.EntityHandle(_operands.Read(code, instruction)));
        var constructs = instruction.OpCode == OpCodes.Newobj;
        var receiver = call.HasReceiver && !constructs ? 1 : 0;
        var pointer = instruction.OpCode == OpCodes.Calli ? 1 : 0;
        return new(call.Arguments + receiver + pointer, constructs || call.ReturnsValue ? [null] : []);
    }
}
