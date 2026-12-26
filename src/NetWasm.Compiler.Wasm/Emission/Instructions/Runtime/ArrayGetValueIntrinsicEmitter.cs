// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class ArrayGetValueIntrinsicEmitter(
    IArrayReceiverValidator receivers,
    IRuntimeImportResolver runtimeImports,
    IAddressInstructionEmitter addresses,
    IImplicitExceptionEmitter exceptions,
    ITypeDescriptorSource descriptors,
    INullableTypeResolver nullableTypes,
    ITypeLayoutProvider types,
    IValueLayoutProvider values,
    IRuntimeObjectLayout objects,
    IKeyedDispatchEmitter keyedDispatch) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var array = request.Local(0, CliValueKind.ManagedReference);
        var result = request.Local(0, CliValueKind.ManagedReference);
        receivers.Validate(request, code, array);
        var elementId = request.Instruction.Context.NumericTemporaryI4;
        var underlying = request.Instruction.Context.NumericTemporaryI4Second;
        var payloadOffset = request.Instruction.Context.ObjectTemporary;
        Get(code, array);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load,
            WasmInstructionOperand.Memory(2, (uint)objects.ArrayElementTypeIdOffset)));
        Set(code, elementId);
        I32(code, 0); Set(code, underlying);
        addresses.Emit(code, 0); Set(code, payloadOffset);
        // The element type's id picks what reading it needs, searched among the element types that need something: a
        // pointer or function pointer element is not supported, and a Nullable<T> element unboxes to T.
        var cases = new List<(ProgramNumber Key, Action Emit)>();
        foreach (var descriptor in descriptors.ConstructedTypeDescriptors)
        {
            if (descriptor.Type.Shape is CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer)
            {
                cases.Add((descriptor.TypeId, () =>
                    exceptions.Emit(code, ManagedExceptionKind.NotSupported, request.Instruction.Context.ManagedThrowFunction)));
                continue;
            }
            // T is boxed only for Nullable<T> array elements; a Nullable<T> that no array holds
            // has no boxed layout and cannot be an element here.
            var type = nullableTypes.Resolve(descriptor.Type);
            if (type is null || !types.GetObjectLayout(type, out var boxed)) continue;
            cases.Add((descriptor.TypeId, () =>
            {
                code.Write(WasmInstruction.Constant(boxed.TypeId, wide: false)); Set(code, underlying);
                addresses.Emit(code, WasmTargetLayout.Align(sizeof(byte), values.GetValueLayout(type).Alignment));
                Set(code, payloadOffset);
            }
            ));
        }
        keyedDispatch.Emit(code, new NumberedDispatch(elementId, false, cases, () => { }));
        Get(code, array);
        Get(code, request.Local(1, CliValueKind.I4));
        Get(code, underlying);
        Get(code, payloadOffset);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                RuntimeImportSymbol.ArrayGetValue, request.Instruction.Target.RuntimeImportSelection))));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalTee,
            WasmInstructionOperand.Unsigned((uint)result)));
        addresses.Emit(code, 1);
        addresses.Emit(code, AddressOperation.Equal);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code, ManagedExceptionKind.OutOfMemory, request.Instruction.Context.ManagedThrowFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static void Set(IWasmInstructionWriter code, int local) => code.Write(
        WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)local)));
    private static void I32(IWasmInstructionWriter code, int value) => code.Write(
        WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value)));

    private static void Get(IWasmInstructionWriter code, int local) => code.Write(
        WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)local)));
}
