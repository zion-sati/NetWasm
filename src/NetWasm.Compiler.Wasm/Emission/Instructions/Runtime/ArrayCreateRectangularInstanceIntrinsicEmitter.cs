// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// Array.CreateInstance for rank-N arrays: selects a constructed rectangular array type by
// element type and rank, then allocates it with the plain or lower-bounded allocator.
// The bounds address holds the lengths followed by the lower bounds. Unknown types leave
// the result null for the caller's NotSupportedException.
internal sealed class ArrayCreateRectangularInstanceIntrinsicEmitter(
    ITypeDescriptorSource descriptors,
    ITypeLayoutProvider types,
    IValueLayoutProvider values,
    IRuntimeImportResolver imports,
    IRootPublicationEmitter roots,
    IAddressInstructionEmitter addresses,
    IRectangularArrayFailureEmitter failures,
    IKeyedDispatchEmitter keyedDispatch,
    IProgramNumberOrderer numbers) : IRuntimeIntrinsicEmitter
{
    // By failure (IRectangularArrayFailureEmitter). CoreLib throws for a negative length before it calls.
    private static readonly ManagedExceptionKind[] Failures =
        [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow, ManagedExceptionKind.ArgumentOutOfRange];

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var elementId = request.Instruction.Context.NumericTemporaryI4;
        var rank = request.Instruction.Context.NumericTemporaryI4Second;
        var result = request.Local(0, CliValueKind.ManagedReference);
        Get(code, request.Local(0, CliValueKind.I4));
        Set(code, elementId);
        Get(code, request.Local(1, CliValueKind.I4));
        Set(code, rank);
        roots.Emit(request.Instruction, code);
        addresses.Emit(code, 0);
        Set(code, result);
        // The element type's id and the rank, as one 64-bit key, pick the rectangular array type to allocate, searched
        // among the program's rectangular arrays.
        var key = request.Instruction.Context.NumericTemporaryI8;
        Get(code, elementId);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64ExtendI32Unsigned));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(32)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64ShiftLeft));
        Get(code, rank);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64ExtendI32Unsigned));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64Or));
        Set(code, key);
        var cases = new List<(ProgramNumber ElementType, int Rank, Action Emit)>();
        foreach (var descriptor in descriptors.ConstructedTypeDescriptors)
        {
            if (descriptor.Type.Shape != CliTypeShape.Array || descriptor.Type.ContainsGenericParameters)
                continue;
            var element = descriptor.Type.ElementType!;
            // An array of references is the shared array of its rank (ArrayCreateSharedInstanceIntrinsicEmitter).
            if (element.StackKind == CliValueKind.ManagedReference)
                continue;
            var typeId = types.GetObjectLayout(element).TypeId;
            cases.Add((typeId, descriptor.Type.ArrayRank, () =>
            {
                Get(code, request.Local(3, CliValueKind.I4));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.If,
                    WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
                Allocate(request, code, descriptor, element, typeId, rank, RuntimeImportSymbol.AllocateBoundedRectangularArray);
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
                Allocate(request, code, descriptor, element, typeId, rank, RuntimeImportSymbol.AllocateRectangularArray);
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
                Get(code, result);
                addresses.Emit(code, AddressOperation.EqualZero);
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.If,
                    WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
                // The allocator checks the shape in CoreCLR's order and names the failure at the bounds address.
                failures.Emit(code, () => Get(code, request.Local(2, CliValueKind.NativeInt)), Failures,
                    request.Instruction.Context.ManagedThrowFunction);
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            }
            ));
        }
        var ordered = new List<(ProgramNumber ElementType, int Rank, Action Emit)>();
        foreach (var (item, step) in numbers.Order(cases.OrderBy(static item => item.Rank), static item => item.ElementType))
        {
            // Of the cases with one key the first is taken.
            if (step != NumberStep.Same || ordered[^1].Rank != item.Rank) ordered.Add(item);
        }
        keyedDispatch.Emit(code, new KeyedDispatch(key, wide: true,
            [.. ordered.Select(static item => new KeyRange(DispatchKey.UpperHalf(item.ElementType, (uint)item.Rank)))],
            index => ordered[index].Emit(), () => { }));
    }

    private void Allocate(
        RuntimeIntrinsicEmissionRequest request,
        IWasmInstructionWriter code,
        ConstructedTypeDescriptorLayout descriptor,
        CliTypeIdentity element,
        ProgramNumber elementTypeId,
        int rank,
        RuntimeImportSymbol import)
    {
        // The element is a value: an array of references is the shared array of its rank.
        Get(code, rank);
        Get(code, request.Local(2, CliValueKind.NativeInt));
        code.Write(WasmInstruction.Constant(descriptor.TypeId, wide: false));
        code.Write(WasmInstruction.Constant(elementTypeId, wide: false));
        I32(code, values.GetValueLayout(element).Size);
        I32(code, 0);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)imports.Resolve(import,
                request.Instruction.Target.RuntimeImportSelection))));
        Set(code, request.Local(0, CliValueKind.ManagedReference));
    }

    private static void Get(IWasmInstructionWriter code, int local) => code.Write(
        WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local)));
    private static void Set(IWasmInstructionWriter code, int local) => code.Write(
        WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)local)));
    private static void I32(IWasmInstructionWriter code, int value) => code.Write(
        WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value)));
}
