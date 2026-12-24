// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

// When the collector keeps runs and end >= cursor + slot, the object is the run's zeroed slot at cursor, so the cursor
// advances and the object takes its type id; otherwise the roots are published and the fallback refills the run. The
// runtime calls fold to constants and one load once inlined: for a collector without runs the bump folds away, and for one
// with runs the fast path's only branch is the run's bound check.
internal sealed class RunAllocationEmitter(
    ITargetLayout layouts,
    IAddressInstructionEmitter addresses,
    IRuntimeImportCallEmitter runtime,
    IRootPublicationEmitter roots,
    IConditionalExceptionEmitter throws) : IRunAllocationEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    private readonly IRootPublicationEmitter _roots = roots ?? throw new ArgumentNullException(nameof(roots));
    private readonly IConditionalExceptionEmitter _throws = throws ?? throw new ArgumentNullException(nameof(throws));

    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, ObjectLayout layout)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        var target = _layouts.Target;
        var selection = request.Target.RuntimeImportSelection;
        var objectTemporary = WasmInstructionOperand.Unsigned((uint)request.Context.ObjectTemporary);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _runtime.Emit(code, RuntimeImportSymbol.AllocationRunsEnabled, selection);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.BranchIf, WasmInstructionOperand.Unsigned(0)));
        EmitRun(code, selection, layout);
        ManagedMemoryEmitter.EmitLoadBySize(code, target, target.ObjectReferenceSize, target.ObjectReferenceSize);
        EmitRun(code, selection, layout);
        ManagedMemoryEmitter.EmitLoadBySize(code, target, 0, target.ObjectReferenceSize);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalTee, objectTemporary));
        EmitSlotEnd(code, selection, layout);
        code.Write(WasmInstruction.NoOperand(target.UsesMemory64 ? WasmOpcodes.I64LessThanUnsigned : WasmOpcodes.I32LessThanUnsigned));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.BranchIf, WasmInstructionOperand.Unsigned(0)));
        EmitRun(code, selection, layout);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, objectTemporary));
        EmitSlotEnd(code, selection, layout);
        ManagedMemoryEmitter.EmitStoreBySize(code, target, 0, target.ObjectReferenceSize);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, objectTemporary));
        EmitTypeId(code, layout);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Store, WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        _roots.Emit(request, code);
        // Refills the run and can collect; once inlined, a direct call to the allocator.
        _addresses.Emit(code, layout.Size);
        EmitTypeId(code, layout);
        _runtime.Emit(code, RuntimeImportSymbol.AllocateObjectFallback, selection);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, objectTemporary));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, objectTemporary));
        _addresses.Emit(code, AddressOperation.EqualZero);
        _throws.Emit(code, ManagedExceptionKind.OutOfMemory, request.Context.ManagedThrowFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    // Pushes the address of the run that code bumps for the layout.
    private void EmitRun(IWasmInstructionWriter code, RuntimeImportSelection selection, ObjectLayout layout)
    {
        _addresses.Emit(code, layout.Size);
        EmitTypeId(code, layout);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(layout.ReferenceOffsets.IsDefaultOrEmpty ? 0 : 1)));
        _runtime.Emit(code, RuntimeImportSymbol.AllocationRun, selection);
    }

    // Adds the bytes the layout's object takes from its run to the cursor on the stack.
    private void EmitSlotEnd(IWasmInstructionWriter code, RuntimeImportSelection selection, ObjectLayout layout)
    {
        _addresses.Emit(code, layout.Size);
        _runtime.Emit(code, RuntimeImportSymbol.AllocationSlot, selection);
        _addresses.Emit(code, AddressOperation.Add);
    }

    private static void EmitTypeId(IWasmInstructionWriter code, ObjectLayout layout) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(layout.TypeId)));
}
