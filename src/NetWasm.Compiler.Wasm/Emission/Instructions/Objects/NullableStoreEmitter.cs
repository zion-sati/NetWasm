// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class NullableStoreEmitter(
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    ITypeLayoutProvider typeLayouts,
    IValueLayoutProvider values,
    IImplicitExceptionEmitter exceptions) : INullableStoreEmitter
{
    public void Emit(
        IWasmInstructionWriter code,
        MethodEmissionContext context,
        Action<IWasmInstructionWriter> target,
        int sourceLocal,
        CliTypeIdentity underlyingType)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(underlyingType);
        var underlying = values.GetValueLayout(underlyingType);
        var boxed = typeLayouts.GetObjectLayout(underlyingType);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)sourceLocal)));
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        EmitTypeCheck(code, sourceLocal, boxed.TypeId, context.ManagedThrowFunction);

        target(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(1)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Store8,
            WasmInstructionOperand.Memory(0, 0)));

        target(code);
        addresses.Emit(code, Align(sizeof(byte), underlying.Alignment));
        addresses.Emit(code, AddressOperation.Add);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)sourceLocal)));
        addresses.Emit(code, WasmTargetLayout.Align(
            layouts.Target.ObjectHeaderSize,
            underlying.Alignment));
        addresses.Emit(code, AddressOperation.Add);
        SmallBlockEmitter.EmitKnownSizeCopy(code, context, underlying.Size, SmallBlockEmitter.WidestChunk(underlying),
            writer => addresses.Emit(writer, underlying.Size));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitTypeCheck(
        IWasmInstructionWriter code,
        int sourceLocal,
        ProgramNumber expectedTypeId,
        OptionalFunctionIndex throwFunction)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)sourceLocal)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.Constant(expectedTypeId, wide: false));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code, ManagedExceptionKind.InvalidCast, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static int Align(int value, int alignment) =>
        checked((value + alignment - 1) / alignment * alignment);
}
