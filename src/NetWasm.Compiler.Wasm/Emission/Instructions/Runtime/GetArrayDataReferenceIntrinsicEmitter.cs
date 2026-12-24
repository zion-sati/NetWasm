// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class GetArrayDataReferenceIntrinsicEmitter(
    ITargetLayout layouts,
    IRuntimeObjectLayout objects,
    IImplicitExceptionEmitter exceptions,
    IAddressInstructionEmitter addresses,
    IReceiverNullProver receiverNulls) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var arrayLocal = request.Local(0, CliValueKind.ManagedReference);
        // An array a null test or an earlier access proved non-null, as a vectorized loop's entry check proves its
        // arrays, needs no check.
        if (!receiverNulls.Proves(request.Instruction))
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(arrayLocal))));
            addresses.Emit(code, AddressOperation.EqualZero);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            exceptions.Emit(code, ManagedExceptionKind.NullReference, request.Instruction.Context.ManagedThrowFunction);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(arrayLocal))));
        // GetArrayDataReference<T>(T[]) takes a one-dimensional array, whose
        // elements are inline; the Array overload may take a rectangular one,
        // whose elements follow its shape, so it reads the data pointer every
        // array keeps.
        if (request.Method.Definition.GenericArity == 1)
        {
            ManagedMemoryEmitter.EmitArrayData(code, layouts.Target, request.Instruction.Context.InlineArrayData);
        }
        else
        {
            ManagedMemoryEmitter.EmitReferenceLoad(code, layouts.Target, objects.ArrayDataPointerOffset);
        }
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)(request.Local(0, CliValueKind.ManagedAddress)))));
    }
}
