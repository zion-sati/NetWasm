// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class EnumGetValuesEmitter(
    IEnumMetadataSource metadata,
    ITypeRepository types,
    IValueLayoutProvider values,
    ITypeLayoutProvider typeLayouts,
    IRuntimeImportResolver runtimeImports,
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    IEnumTypeArgumentValidator typeArguments,
    IImplicitExceptionEmitter exceptions,
    IKeyedDispatchEmitter keyedDispatch) : IEnumGetValuesEmitter
{
    public void EmitGetValues(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        if (request.Method.MethodArguments.Length == 0)
        {
            EmitTypeBased(request, code);
            return;
        }
        if (request.Method.MethodArguments.Length != 1)
            throw new InvalidOperationException("enum get-values intrinsic requires one enum type argument");
        var enumType = request.Method.MethodArguments[0];
        var entry = metadata.EnumMetadata
            .SingleOrDefault(candidate => candidate.EnumType.Equals(enumType));
        if (entry.TypeId.IsNone)
            throw new InvalidOperationException($"enum metadata is unavailable for '{enumType.CanonicalName}'");

        var result = request.Local(0, CliValueKind.ManagedReference);
        var temporary = request.Instruction.Context.NumericTemporaryI4;
        var definition = types.GetTypeDefinition(entry.Type);
        var isUnderlying = request.Method.Definition.Name ==
            "InternalGetValuesAsUnderlyingType";
        var elementType = isUnderlying ? definition.EnumUnderlyingType : enumType;
        var elementLayout = values.GetValueLayout(elementType);
        var arrayTypeId = typeLayouts.GetObjectLayout(
            CliTypeIdentity.SzArray(elementType)).TypeId;
        WriteI32(code, entry.Members.Length);
        code.Write(WasmInstruction.Constant(arrayTypeId, wide: false));
        code.Write(WasmInstruction.Constant(typeLayouts.GetObjectLayout(elementType).TypeId, wide: false));
        WriteI32(code, elementLayout.Size);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                RuntimeImportSymbol.AllocateValueArray))));
        EmitStoreAllocation(code, result, request.Instruction.Context.ManagedThrowFunction);

        for (var index = 0; index < entry.Members.Length; index++)
        {
            WriteI32(code, index);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)temporary)));
            ManagedMemoryEmitter.EmitArrayElementAddress(
                code, layouts.Target, result, temporary, request.Instruction.Context.InlineArrayData, elementLayout.Size);
            if (definition.EnumUnderlyingType.StackKind == CliValueKind.I8)
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I64Constant,
                    WasmInstructionOperand.Signed64(unchecked((long)entry.Members[index].RawValue))));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I64Store,
                    WasmInstructionOperand.Memory(3, 0)));
            }
            else
            {
                WriteI32(code, unchecked((int)entry.Members[index].RawValue));
                ManagedMemoryEmitter.EmitStoreBySize(
                    code, layouts.Target, 0, elementLayout.Size);
            }
        }
    }

    private void EmitTypeBased(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var type = request.Local(0, CliValueKind.ManagedReference);
        var underlyingType = request.Local(1, CliValueKind.I4);
        var result = request.Local(0, CliValueKind.ManagedReference);
        // Filling an array mutates its index. Keep the validated type id intact
        // while later enum cases compare it, including enums sharing a definition.
        var typeId = request.Instruction.Context.NumericTemporaryI4Second;
        var temporary = request.Instruction.Context.NumericTemporaryI4;
        typeArguments.Validate(code, type, typeId, request.Instruction.Context.ManagedThrowFunction);
        addresses.Emit(code, 0);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)result)));
        // The enum type's id picks its metadata, searched among the enums the program describes.
        var cases = new List<(ProgramNumber Key, Action Emit)>();
        foreach (var entry in metadata.EnumMetadata)
        {
            var definition = types.GetTypeDefinition(entry.Type);
            var element = definition.EnumUnderlyingType;
            var elementLayout = values.GetValueLayout(element);
            cases.Add((entry.TypeId, () =>
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.LocalGet,
                    WasmInstructionOperand.Unsigned((uint)underlyingType)));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.If,
                    WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
                EmitArray(
                    code,
                    result,
                    temporary,
                    entry,
                    element,
                    elementLayout,
                    typeLayouts.GetObjectLayout(CliTypeIdentity.SzArray(element)).TypeId,
                    typeLayouts.GetObjectLayout(element).TypeId,
                    request.Instruction.Context.InlineArrayData,
                    request.Instruction.Context.ManagedThrowFunction);
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
                if (entry.IsOpenDefinition)
                {
                    exceptions.Emit(code, ManagedExceptionKind.NotSupported, request.Instruction.Context.ManagedThrowFunction);
                }
                else
                {
                    var enumType = entry.EnumType;
                    var enumLayout = values.GetValueLayout(enumType);
                    EmitArray(
                        code,
                        result,
                        temporary,
                        entry,
                        enumType,
                        enumLayout,
                        typeLayouts.GetObjectLayout(CliTypeIdentity.SzArray(enumType)).TypeId,
                        entry.TypeId,
                        request.Instruction.Context.InlineArrayData,
                        request.Instruction.Context.ManagedThrowFunction);
                }
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            }
            ));
        }
        keyedDispatch.Emit(code, new NumberedDispatch(typeId, false, cases, () => { }));
    }

    private void EmitArray(
        IWasmInstructionWriter code,
        int result,
        int temporary,
        EnumMetadataLayout entry,
        CliTypeIdentity element,
        ValueLayout elementLayout,
        ProgramNumber arrayTypeId,
        ProgramNumber elementTypeId,
        bool inlineData,
        OptionalFunctionIndex throwFunction)
    {
        WriteI32(code, entry.Members.Length);
        code.Write(WasmInstruction.Constant(arrayTypeId, wide: false));
        code.Write(WasmInstruction.Constant(elementTypeId, wide: false));
        WriteI32(code, elementLayout.Size);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                RuntimeImportSymbol.AllocateValueArray))));
        EmitStoreAllocation(code, result, throwFunction);
        for (var index = 0; index < entry.Members.Length; index++)
        {
            WriteI32(code, index);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)temporary)));
            ManagedMemoryEmitter.EmitArrayElementAddress(
                code, layouts.Target, result, temporary, inlineData, elementLayout.Size);
            if (element.StackKind == CliValueKind.I8)
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I64Constant,
                    WasmInstructionOperand.Signed64(unchecked((long)entry.Members[index].RawValue))));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I64Store,
                    WasmInstructionOperand.Memory(3, 0)));
            }
            else
            {
                WriteI32(code, unchecked((int)entry.Members[index].RawValue));
                ManagedMemoryEmitter.EmitStoreBySize(code, layouts.Target, 0, elementLayout.Size);
            }
        }
    }

    // The elements are stored through the array, so a failed allocation throws before the
    // first store instead of writing through the null reference.
    private void EmitStoreAllocation(IWasmInstructionWriter code, int result, OptionalFunctionIndex throwFunction)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalTee,
            WasmInstructionOperand.Unsigned((uint)result)));
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code, ManagedExceptionKind.OutOfMemory, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static void WriteI32(IWasmInstructionWriter code, int value) => code.Write(
        WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value)));

}
