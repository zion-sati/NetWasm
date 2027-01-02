// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class NullableBoxEmitter(
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    ITypeLayoutProvider typeLayouts,
    IValueLayoutProvider values,
    IObjectAllocationCallEmitter allocationCalls,
    IImplicitExceptionEmitter exceptions,
    ITypeDefinitionResolver definitions) : INullableBoxEmitter
{
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));

    private static readonly CliTypeIdentity BooleanType =
        CliTypeIdentity.Primitive("bool", CliValueKind.I4);

    public void Emit(
        InstructionEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity underlyingType)
    {
        var slot = request.Stack.Count - 1;
        var sourceLocal = GetStackLocal(request, slot, CliValueKind.ValueType);
        var targetLocal = GetStackLocal(request, slot, CliValueKind.ManagedReference);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)sourceLocal)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)request.Context.ObjectTemporary)));
        Emit(code, underlyingType, request.Context.ObjectTemporary, targetLocal, request.Context.ManagedThrowFunction,
            request.Target.ObjectAllocation, request.Context.VectorScratch);
        request.Stack[slot] = CliValueKind.ManagedReference;
    }

    public void Emit(
        IWasmInstructionWriter code,
        CliTypeIdentity underlyingType,
        int sourceAddressLocal,
        int targetLocal,
        OptionalFunctionIndex throwFunction,
        ObjectAllocationPolicy allocation,
        VectorScratch scratch)
    {
        if (sourceAddressLocal == targetLocal)
        {
            throw new ArgumentException(
                "Nullable boxing requires distinct source and target locals.",
                nameof(targetLocal));
        }

        // The same code for an enum whichever name of Nullable<T> the program met first.
        underlyingType = StackStorageTypes.Settle(underlyingType, _definitions);

        var underlying = values.GetValueLayout(underlyingType);
        var boxed = typeLayouts.GetObjectLayout(underlyingType);
        addresses.Emit(code, 0);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)targetLocal)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)sourceAddressLocal)));
        ManagedMemoryEmitter.EmitLoadByType(
            code,
            layouts.Target,
            0,
            BooleanType,
            sizeof(byte));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));

        allocationCalls.Emit(code, allocation, boxed);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalTee,
            WasmInstructionOperand.Unsigned((uint)targetLocal)));
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code, ManagedExceptionKind.OutOfMemory, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)targetLocal)));
        addresses.Emit(code, WasmTargetLayout.Align(
            layouts.Target.ObjectHeaderSize,
            underlying.Alignment));
        addresses.Emit(code, AddressOperation.Add);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)sourceAddressLocal)));
        addresses.Emit(code, Align(sizeof(byte), underlying.Alignment));
        addresses.Emit(code, AddressOperation.Add);
        if (underlyingType.StackKind == CliValueKind.ValueType)
        {
            addresses.Emit(code, underlying.Size);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Prefixed,
                WasmInstructionOperand.PrefixedTriple(
                    WasmOpcodes.MemoryCopy,
                    0,
                    0)));
        }
        else
        {
            ManagedMemoryEmitter.EmitLoadByType(
                code,
                layouts.Target,
                0,
                underlyingType,
                underlying.Size, scratch: scratch);
            ManagedMemoryEmitter.EmitStoreByType(
                code,
                layouts.Target,
                0,
                underlyingType,
                underlying.Size, scratch: scratch);
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private int GetStackLocal(
        InstructionEmissionRequest request,
        int slot,
        CliValueKind type) => WasmLocalLayoutPlanner.GetEvaluationStackLocal(
        request.Context.StackLocals,
        slot,
        type,
        layouts.Target);

    private static int Align(int value, int alignment) =>
        checked((value + alignment - 1) / alignment * alignment);
}
