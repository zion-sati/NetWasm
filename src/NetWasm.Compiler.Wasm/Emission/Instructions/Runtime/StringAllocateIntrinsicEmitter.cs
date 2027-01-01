// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Support;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// String.FastAllocateString, which every string comes from: a zeroed string of the
// length. As on .NET 11, a length past string's MaxLength, a negative one included,
// and an allocation that fails are both OutOfMemoryException: the runtime refuses
// such a length, so one check of its result covers both. Where the call left its roots to
// this (CallEmissionRequest.LeavesRootsToTargets), a short string takes its slot from a run
// first, which never collects, and only the fallback publishes them.
internal sealed class StringAllocateIntrinsicEmitter(
    ITypeLayoutProvider types,
    IRuntimeImportResolver imports,
    IAddressInstructionEmitter addresses,
    IImplicitExceptionEmitter exceptions,
    IRootPublicationEmitter roots) : IRuntimeIntrinsicEmitter
{
    private readonly IRootPublicationEmitter _roots = roots ?? throw new ArgumentNullException(nameof(roots));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var result = request.Local(0, CliValueKind.ManagedReference);
        if (!request.Call.LeavesRootsToTargets)
        {
            // The character the runtime fills the string with.
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
            EmitAllocation(request, code, RuntimeImportSymbol.AllocateString, result);
            EmitWhereNull(code, () => EmitFailure(request, code));
            return;
        }
        // The result's local may be the length's, which the fallback still needs.
        var made = request.Instruction.Context.ObjectTemporary;
        EmitAllocation(request, code, RuntimeImportSymbol.AllocateStringFromRun, made);
        EmitWhereNull(code, () =>
        {
            _roots.Emit(request.Instruction, code);
            EmitAllocation(request, code, RuntimeImportSymbol.AllocateStringFallback, made);
            EmitWhereNull(code, () => EmitFailure(request, code));
        });
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)made)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)result)));
    }

    // The string of the length into a local, which it leaves on the stack.
    private void EmitAllocation(
        RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, RuntimeImportSymbol allocation, int target)
    {
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)request.Local(0, CliValueKind.I4))));
        code.Write(WasmInstruction.Constant(types.StringTypeId, wide: false));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)imports.Resolve(
            allocation, request.Instruction.Target.RuntimeImportSelection))));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalTee, WasmInstructionOperand.Unsigned((uint)target)));
    }

    private void EmitWhereNull(IWasmInstructionWriter code, Action emit)
    {
        addresses.Emit(code, AddressOperation.EqualZero);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        emit();
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private void EmitFailure(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code) =>
        exceptions.Emit(code, ManagedExceptionKind.OutOfMemory, request.Instruction.Context.ManagedThrowFunction);
}
