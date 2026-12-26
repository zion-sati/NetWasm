// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class RectangularArrayAllocationEmitter(
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    ITypeLayoutProvider typeLayouts,
    IValueLayoutProvider values,
    ICilTypeOperandResolver types,
    IRuntimeImportResolver runtimeImports,
    IRectangularArrayFailureEmitter failures) : InstructionCommandProvider
{
    // By failure (IRectangularArrayFailureEmitter): out of memory, a negative length, then for a shape with lower bounds
    // one whose last index passes int.MaxValue.
    private static readonly ManagedExceptionKind[] Failures =
        [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow];
    private static readonly ManagedExceptionKind[] BoundedFailures =
        [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow, ManagedExceptionKind.ArgumentOutOfRange];

    public override ImmutableArray<InstructionCommand> Commands =>
    [
        new(
            CilOperation.NewRectangularArray,
            InstructionFamily.ArraysFieldsStatics,
            Emit),
        new(
            CilOperation.NewBoundedRectangularArray,
            InstructionFamily.ArraysFieldsStatics,
            Emit),
    ];

    private void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code)
    {
        var arrayType = types.Resolve(request.Instruction, request.Header.MethodInstance);
        var elementType = arrayType.ElementType!;
        var bounded = request.Instruction.Operation == CilOperation.NewBoundedRectangularArray;
        var argumentCount = arrayType.ArrayRank * (bounded ? 2 : 1);
        var firstLengthSlot = request.Stack.Count - argumentCount;
        var scratchOffset = request.Context.ValueLayout.TemporaryOffsets[
            request.Instruction.Offset];
        for (var dimension = 0; dimension < arrayType.ArrayRank; dimension++)
        {
            var lengthLocal = GetStackLocal(
                request.Context,
                firstLengthSlot + (bounded ? dimension * 2 + 1 : dimension),
                CliValueKind.I4);
            if (bounded)
            {
                var lowerLocal = GetStackLocal(
                    request.Context, firstLengthSlot + dimension * 2, CliValueKind.I4);
                Get(code, request.Context.ValueFrame);
                addresses.Emit(code, checked(scratchOffset + (arrayType.ArrayRank + dimension) * sizeof(int)));
                addresses.Emit(code, AddressOperation.Add);
                Get(code, lowerLocal);
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Store, WasmInstructionOperand.Memory(2, 0)));
            }

            Get(code, request.Context.ValueFrame);
            addresses.Emit(code, checked(scratchOffset + dimension * sizeof(int)));
            addresses.Emit(code, AddressOperation.Add);
            Get(code, lengthLocal);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Store,
                WasmInstructionOperand.Memory(2, 0)));
        }

        WriteI32(code, arrayType.ArrayRank);
        Get(code, request.Context.ValueFrame);
        addresses.Emit(code, scratchOffset);
        addresses.Emit(code, AddressOperation.Add);
        code.Write(WasmInstruction.Constant(typeLayouts.GetObjectLayout(arrayType).TypeId, wide: false));
        code.Write(WasmInstruction.Constant(typeLayouts.GetObjectLayout(elementType).TypeId, wide: false));
        var elementsAreReferences = elementType.StackKind == CliValueKind.ManagedReference;
        WriteI32(code, elementsAreReferences ? 0 : values.GetValueLayout(elementType).Size);
        WriteI32(code, elementsAreReferences ? 1 : 0);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                bounded
                    ? RuntimeImportSymbol.AllocateBoundedRectangularArray
                    : RuntimeImportSymbol.AllocateRectangularArray))));
        var arrayLocal = GetStackLocal(
            request.Context,
            firstLengthSlot,
            CliValueKind.ManagedReference);
        Set(code, arrayLocal);
        Get(code, arrayLocal);
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        // The allocator checks the shape in CoreCLR's order and names the failure in the shape's first length.
        failures.Emit(
            code,
            () =>
            {
                Get(code, request.Context.ValueFrame);
                addresses.Emit(code, scratchOffset);
                addresses.Emit(code, AddressOperation.Add);
            },
            bounded ? BoundedFailures : Failures,
            request.Context.ManagedThrowFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

        request.Stack.RemoveRange(
            firstLengthSlot + 1,
            argumentCount - 1);
        request.Stack[firstLengthSlot] = CliValueKind.ManagedReference;
    }

    private int GetStackLocal(
        MethodEmissionContext context,
        int slot,
        CliValueKind type) => WasmLocalLayoutPlanner.GetEvaluationStackLocal(
        context.StackLocals,
        slot,
        type,
        layouts.Target);

    private static void Get(IWasmInstructionWriter code, int local) => code.Write(
        WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)local)));

    private static void Set(IWasmInstructionWriter code, int local) => code.Write(
        WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)local)));

    private static void WriteI32(IWasmInstructionWriter code, int value) => code.Write(
        WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(value)));
}
