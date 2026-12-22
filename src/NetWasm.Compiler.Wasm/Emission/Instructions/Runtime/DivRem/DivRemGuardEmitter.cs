// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;

// The checks the operands could fail, but those the body's integer check proof rules out, as a division's.
internal sealed class DivRemGuardEmitter(IImplicitExceptionEmitter exceptions) : IDivRemGuardEmitter
{
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public void Emit(DivRemOperation operation, IWasmInstructionWriter code)
    {
        var request = operation.Request;
        var header = request.Instruction.Header;
        var call = request.Instruction.Instruction;
        var throwFunction = request.Instruction.Context.ManagedThrowFunction;
        if (header.IntegerCheckProof?.ProvesNonZeroDivisor(header.Instructions, call) != true)
        {
            EmitZeroGuard(code, operation, throwFunction);
        }
        if (!operation.Unsigned && RequiresOverflowGuard(operation.Element) &&
            header.IntegerCheckProof?.ProvesNoOverflow(header.Instructions, call) != true)
        {
            EmitOverflowGuard(code, operation, throwFunction);
        }
    }

    private void EmitZeroGuard(IWasmInstructionWriter code, DivRemOperation operation, OptionalFunctionIndex throwFunction)
    {
        DivRemCode.Get(code, operation.Right);
        code.Write(WasmInstruction.NoOperand(
            operation.UsesI64 ? WasmOpcodes.I64EqualZero : WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _exceptions.Emit(code, ManagedExceptionKind.DivideByZero, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitOverflowGuard(IWasmInstructionWriter code, DivRemOperation operation, OptionalFunctionIndex throwFunction)
    {
        var usesI64 = operation.UsesI64;
        DivRemCode.Get(code, operation.SavedLeft);
        code.Write(WasmInstruction.WithOperand(
            usesI64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant,
            usesI64
                ? WasmInstructionOperand.Signed64(long.MinValue)
                : WasmInstructionOperand.Signed(int.MinValue)));
        code.Write(WasmInstruction.NoOperand(
            usesI64 ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal));
        DivRemCode.Get(code, operation.Right);
        code.Write(WasmInstruction.WithOperand(
            usesI64 ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant,
            usesI64
                ? WasmInstructionOperand.Signed64(-1)
                : WasmInstructionOperand.Signed(-1)));
        code.Write(WasmInstruction.NoOperand(
            usesI64 ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32And));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _exceptions.Emit(code, ManagedExceptionKind.Overflow, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static bool RequiresOverflowGuard(CliTypeIdentity type) =>
        type.CanonicalName is
            "primitive:i4" or "primitive:i8" or "primitive:nativeint";
}
