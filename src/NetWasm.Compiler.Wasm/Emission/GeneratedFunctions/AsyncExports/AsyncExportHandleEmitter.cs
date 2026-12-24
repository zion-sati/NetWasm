// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal sealed class AsyncExportHandleEmitter(
    ITargetLayout layouts,
    IRuntimeImportCallEmitter runtime,
    IReferenceComparisonEmitter comparisons,
    IConditionalExceptionEmitter throws) : IAsyncExportHandleEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    private readonly IReferenceComparisonEmitter _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IConditionalExceptionEmitter _throws = throws ?? throw new ArgumentNullException(nameof(throws));

    public void Emit(IWasmInstructionWriter code, AsyncExportFrame frame, RuntimeImportSelection runtimeImports, OptionalFunctionIndex throwFunction)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(frame);
        Get(code, frame.TaskLocal);
        _comparisons.Emit(code, ReferenceComparison.EqualZero);
        _throws.Emit(code, ManagedExceptionKind.NullReference, throwFunction);
        // Making a handle can collect, so the task is rooted meanwhile.
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(1)));
        _runtime.Emit(code, RuntimeImportSymbol.RootFrameEnter, runtimeImports);
        Set(code, frame.RootFrameLocal);
        Get(code, frame.RootFrameLocal);
        Get(code, frame.TaskLocal);
        ManagedMemoryEmitter.EmitStoreBySize(code, _layouts.Target, 0, _layouts.Target.ObjectReferenceSize);
        Get(code, frame.TaskLocal);
        _runtime.Emit(code, RuntimeImportSymbol.HandleNew, runtimeImports);
        Set(code, frame.HandleLocal);
        Get(code, frame.RootFrameLocal);
        _runtime.Emit(code, RuntimeImportSymbol.RootFrameLeave, runtimeImports);
        Get(code, frame.HandleLocal);
        _comparisons.Emit(code, ReferenceComparison.EqualZero, CliValueKind.I4);
        _throws.Emit(code, ManagedExceptionKind.OutOfMemory, throwFunction);
    }

    private static void Get(IWasmInstructionWriter code, int local) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local)));

    private static void Set(IWasmInstructionWriter code, int local) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)local)));
}
