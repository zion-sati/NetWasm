// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission;

internal sealed class CheckedBinaryEmitter(
    WasmTargetLayout target,
    IImplicitExceptionEmitter exceptions) : ICheckedBinaryEmitter
{
    public void Emit(
        IWasmInstructionWriter code,
        CilOperation operation,
        CliValueKind type,
        int leftLocal,
        int rightLocal,
        int resultLocal,
        OptionalFunctionIndex throwFunction)
    {
        var usesI64 = type == CliValueKind.I8 ||
                      type == CliValueKind.NativeInt && target.UsesMemory64;
        if (operation == CilOperation.MultiplyCheckedUnsigned)
        {
            EmitUnsignedMultiply(code, usesI64, leftLocal, rightLocal, resultLocal, throwFunction);
            return;
        }
        if (operation is CilOperation.AddCheckedUnsigned or
            CilOperation.SubtractCheckedUnsigned)
        {
            EmitUnsignedAddOrSubtract(
                code,
                operation,
                usesI64,
                leftLocal,
                rightLocal,
                resultLocal, throwFunction);
            return;
        }

        WriteLocalGet(code, leftLocal);
        WriteLocalGet(code, rightLocal);
        switch (operation)
        {
            case CilOperation.AddChecked:
                WriteOperation(code, usesI64 ? WasmOpcodes.I64Add : WasmOpcodes.I32Add);
                break;
            case CilOperation.SubtractChecked:
                WriteOperation(code, usesI64 ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract);
                break;
            case CilOperation.MultiplyChecked:
                WriteOperation(code, usesI64 ? WasmOpcodes.I64Multiply : WasmOpcodes.I32Multiply);
                break;
            default:
                throw new InvalidOperationException(
                    $"{operation} is not a checked binary operation.");
        }
        WriteLocalSet(code, resultLocal);
        if (operation == CilOperation.MultiplyChecked)
        {
            if (usesI64)
            {
                EmitSigned64MultiplyCheck(code, leftLocal, rightLocal, resultLocal, throwFunction);
            }
            else
            {
                EmitWideningMultiplyCheck(code, signed: true, leftLocal, rightLocal, resultLocal, throwFunction);
            }
            return;
        }
        EmitSignedAddOrSubtractCheck(
            code,
            operation,
            usesI64,
            leftLocal,
            rightLocal,
            resultLocal, throwFunction);
    }

    private void EmitUnsignedAddOrSubtract(
        IWasmInstructionWriter code,
        CilOperation operation,
        bool usesI64,
        int leftLocal,
        int rightLocal,
        int resultLocal,
        OptionalFunctionIndex throwFunction)
    {
        WriteLocalGet(code, leftLocal);
        WriteLocalGet(code, rightLocal);
        if (operation == CilOperation.AddCheckedUnsigned)
        {
            WriteOperation(code, usesI64 ? WasmOpcodes.I64Add : WasmOpcodes.I32Add);
        }
        else
        {
            WriteOperation(code, usesI64 ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract);
        }
        WriteLocalSet(code, resultLocal);
        WriteLocalGet(code, operation == CilOperation.AddCheckedUnsigned
            ? resultLocal
            : leftLocal);
        WriteLocalGet(code, operation == CilOperation.AddCheckedUnsigned
            ? leftLocal
            : rightLocal);
        WriteOperation(code, usesI64
            ? WasmOpcodes.I64LessThanUnsigned
            : WasmOpcodes.I32LessThanUnsigned);
        WriteBlockInstruction(code, WasmOpcodes.If);
        exceptions.Emit(code, ManagedExceptionKind.Overflow, throwFunction);
        WriteOperation(code, WasmOpcodes.End);
    }

    private void EmitSignedAddOrSubtractCheck(
        IWasmInstructionWriter code,
        CilOperation operation,
        bool usesI64,
        int leftLocal,
        int rightLocal,
        int resultLocal,
        OptionalFunctionIndex throwFunction)
    {
        WriteLocalGet(code, leftLocal);
        WriteLocalGet(code, operation == CilOperation.AddChecked ? resultLocal : rightLocal);
        WriteOperation(code, usesI64 ? WasmOpcodes.I64Xor : WasmOpcodes.I32Xor);
        WriteLocalGet(code, operation == CilOperation.AddChecked ? rightLocal : leftLocal);
        WriteLocalGet(code, resultLocal);
        if (usesI64)
        {
            WriteOperation(code, WasmOpcodes.I64Xor);
            WriteOperation(code, WasmOpcodes.I64And);
            WriteConstant(code, 0, true);
            WriteOperation(code, WasmOpcodes.I64LessThanSigned);
        }
        else
        {
            WriteOperation(code, WasmOpcodes.I32Xor);
            WriteOperation(code, WasmOpcodes.I32And);
            WriteConstant(code, 0, false);
            WriteOperation(code, WasmOpcodes.I32LessThanSigned);
        }
        WriteBlockInstruction(code, WasmOpcodes.If);
        exceptions.Emit(code, ManagedExceptionKind.Overflow, throwFunction);
        WriteOperation(code, WasmOpcodes.End);
    }

    // A 64-bit product has no wider type to be checked in: it overflows where the right operand is -1 and the left is
    // the minimum, or where dividing it back by a right operand that is not zero does not give the left.
    private void EmitSigned64MultiplyCheck(
        IWasmInstructionWriter code,
        int leftLocal,
        int rightLocal,
        int resultLocal,
        OptionalFunctionIndex throwFunction)
    {
        WriteLocalGet(code, rightLocal);
        WriteOperation(code, WasmOpcodes.I64EqualZero);
        WriteBlockInstruction(code, WasmOpcodes.If);
        WriteOperation(code, WasmOpcodes.Else);
        WriteLocalGet(code, leftLocal);
        WriteConstant(code, long.MinValue, true);
        WriteOperation(code, WasmOpcodes.I64Equal);
        WriteLocalGet(code, rightLocal);
        WriteConstant(code, -1L, true);
        WriteOperation(code, WasmOpcodes.I64Equal);
        WriteOperation(code, WasmOpcodes.I32And);
        WriteBlockInstruction(code, WasmOpcodes.If);
        exceptions.Emit(code, ManagedExceptionKind.Overflow, throwFunction);
        WriteOperation(code, WasmOpcodes.End);
        WriteLocalGet(code, resultLocal);
        WriteLocalGet(code, rightLocal);
        WriteOperation(code, WasmOpcodes.I64DivideSigned);
        WriteLocalGet(code, leftLocal);
        WriteOperation(code, WasmOpcodes.I64Equal);
        WriteOperation(code, WasmOpcodes.I32EqualZero);
        WriteBlockInstruction(code, WasmOpcodes.If);
        exceptions.Emit(code, ManagedExceptionKind.Overflow, throwFunction);
        WriteOperation(code, WasmOpcodes.End);
        WriteOperation(code, WasmOpcodes.End);
    }

    private void EmitUnsignedMultiply(
        IWasmInstructionWriter code,
        bool usesI64,
        int leftLocal,
        int rightLocal,
        int resultLocal,
        OptionalFunctionIndex throwFunction)
    {
        WriteLocalGet(code, leftLocal);
        WriteLocalGet(code, rightLocal);
        WriteOperation(code, usesI64 ? WasmOpcodes.I64Multiply : WasmOpcodes.I32Multiply);
        WriteLocalSet(code, resultLocal);
        if (!usesI64)
        {
            EmitWideningMultiplyCheck(code, signed: false, leftLocal, rightLocal, resultLocal, throwFunction);
            return;
        }
        // A 64-bit product overflows where dividing it back by a right operand that is not zero does not give the left.
        WriteLocalGet(code, rightLocal);
        WriteOperation(code, WasmOpcodes.I64EqualZero);
        WriteBlockInstruction(code, WasmOpcodes.If);
        WriteOperation(code, WasmOpcodes.Else);
        WriteLocalGet(code, resultLocal);
        WriteLocalGet(code, rightLocal);
        WriteOperation(code, WasmOpcodes.I64DivideUnsigned);
        WriteLocalGet(code, leftLocal);
        WriteOperation(code, WasmOpcodes.I64Equal);
        WriteOperation(code, WasmOpcodes.I32EqualZero);
        WriteBlockInstruction(code, WasmOpcodes.If);
        exceptions.Emit(code, ManagedExceptionKind.Overflow, throwFunction);
        WriteOperation(code, WasmOpcodes.End);
        WriteOperation(code, WasmOpcodes.End);
    }

    // A 32-bit product overflows exactly when the 64-bit product of the extended operands differs from the extended
    // 32-bit result: a multiply, not the divide that checking the product back would take (tens of cycles on x64).
    private void EmitWideningMultiplyCheck(
        IWasmInstructionWriter code,
        bool signed,
        int leftLocal,
        int rightLocal,
        int resultLocal,
        OptionalFunctionIndex throwFunction)
    {
        var extend = signed ? WasmOpcodes.I64ExtendI32Signed : WasmOpcodes.I64ExtendI32Unsigned;
        WriteLocalGet(code, leftLocal);
        WriteOperation(code, extend);
        WriteLocalGet(code, rightLocal);
        WriteOperation(code, extend);
        WriteOperation(code, WasmOpcodes.I64Multiply);
        WriteLocalGet(code, resultLocal);
        WriteOperation(code, extend);
        WriteOperation(code, WasmOpcodes.I64Equal);
        WriteOperation(code, WasmOpcodes.I32EqualZero);
        WriteBlockInstruction(code, WasmOpcodes.If);
        exceptions.Emit(code, ManagedExceptionKind.Overflow, throwFunction);
        WriteOperation(code, WasmOpcodes.End);
    }

    private static void WriteLocalGet(IWasmInstructionWriter code, int local)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(local);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)local)));
    }

    private static void WriteLocalSet(IWasmInstructionWriter code, int local)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(local);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)local)));
    }

    private static void WriteOperation(IWasmInstructionWriter code, byte opcode)
    {
        code.Write(WasmInstruction.NoOperand(opcode));
    }

    private static void WriteBlockInstruction(
        IWasmInstructionWriter code,
        byte opcode)
    {
        code.Write(WasmInstruction.WithOperand(
            opcode,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
    }

    private static void WriteConstant(
        IWasmInstructionWriter code,
        long value,
        bool usesI64)
    {
        code.Write(usesI64
            ? WasmInstruction.WithOperand(
                WasmOpcodes.I64Constant,
                WasmInstructionOperand.Signed64(value))
            : WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed((int)value)));
    }
}
