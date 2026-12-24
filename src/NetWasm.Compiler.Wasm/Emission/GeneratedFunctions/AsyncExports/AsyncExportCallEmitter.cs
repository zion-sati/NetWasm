// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

// A returned task is the call's result; a returned value task is kept in a value frame while its AsTask makes the task.
internal sealed class AsyncExportCallEmitter(
    ITargetLayout layouts,
    IValueLayoutProvider valueLayouts,
    IRuntimeImportCallEmitter runtime,
    IAsyncExportArgumentEmitter arguments,
    IValueTypeResultConventionFactory resultConventions) : IAsyncExportCallEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueLayoutProvider _valueLayouts = valueLayouts ?? throw new ArgumentNullException(nameof(valueLayouts));
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    private readonly IAsyncExportArgumentEmitter _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IValueTypeResultConventionFactory _resultConventions =
        resultConventions ?? throw new ArgumentNullException(nameof(resultConventions));

    public void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(functionIndices);
        if (export.Binding.Return.Kind != JavaScriptAsyncReturnKind.ValueTask)
        {
            EmitCall(code, export, frame, functionIndices);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)frame.TaskLocal)));
            return;
        }

        var returned = export.Method.Signature.ReturnSignatureType;
        var valueFrame = WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.ValueFrameLocal));
        ManagedMemoryEmitter.EmitAddressConstant(code, _layouts.Target, _valueLayouts.GetValueLayout(returned).Size);
        _runtime.Emit(code, RuntimeImportSymbol.ValueFrameEnter, export.RuntimeImports);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)frame.ValueFrameLocal)));
        // The method takes the frame's address first, or its returned fields are stored there after the call.
        _resultConventions.Create(returned).Emit(code,
            writer => writer.Write(valueFrame),
            new(StructResultLocals.Sequential(frame.FirstResultFieldLocal, frame.ResultFieldKinds)),
            writer => EmitCall(writer, export, frame, functionIndices));
        code.Write(valueFrame);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(export.Binding.ValueTaskAsTask!))));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)frame.TaskLocal)));
        code.Write(valueFrame);
        _runtime.Emit(code, RuntimeImportSymbol.ValueFrameLeave, export.RuntimeImports);
    }

    private void EmitCall(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, IFunctionIndexResolver functionIndices)
    {
        _arguments.Emit(code, export, frame, functionIndices);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(export.Method.Key))));
    }
}
