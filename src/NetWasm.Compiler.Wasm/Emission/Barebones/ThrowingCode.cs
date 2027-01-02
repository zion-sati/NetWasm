// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Whether an exception can leave a part of a method. A check that fails stops the program, and so do an allocation and a static
// constructor that fail.
internal static class ThrowingCode
{
    public static bool CanThrow(StructuredMethod method, int offset, int length)
    {
        var instructions = method.Header.Instructions;
        var end = CilInstructionIndex.At(instructions, offset + length);
        for (var index = CilInstructionIndex.At(instructions, offset); index < end; index++)
        {
            if (LetsAnExceptionOut(instructions[index])) return true;
        }
        return false;
    }

    private static bool LetsAnExceptionOut(CilInstruction instruction) =>
        instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.CallIndirect or CilOperation.NewObject ||
        instruction is { Operation: CilOperation.Throw, Operand: not CilOperand.NeverRuns };
}
