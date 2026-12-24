// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal sealed class AsyncExportParameterEmitter(
    ITargetLayout layouts,
    IRuntimeImportCallEmitter runtime,
    IJavaScriptReferenceArgumentEmitter references,
    IJavaScriptValueFrameEmitter valueFrames) : IAsyncExportParameterEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    private readonly IJavaScriptReferenceArgumentEmitter _references = references ?? throw new ArgumentNullException(nameof(references));
    private readonly IJavaScriptValueFrameEmitter _valueFrames = valueFrames ?? throw new ArgumentNullException(nameof(valueFrames));

    public void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, OptionalFunctionIndex throwFunction)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(frame);
        if (!frame.References.IsEmpty)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(frame.References.Count)));
            _runtime.Emit(code, RuntimeImportSymbol.RootFrameEnter, export.RuntimeImports);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)frame.ArgumentFrameLocal)));
            var target = new InteropMarshallingTarget(export.InteropImports!);
            foreach (var (parameter, reference) in frame.References)
            {
                _references.Emit(code, reference.Type, frame.ParameterLocals[parameter], frame.ArgumentLocal,
                    frame.TemporaryI4, frame.ObjectTemporary, target, throwFunction);
                ManagedMemoryEmitter.EmitRootSlotStore(code, _layouts.Target, frame.ArgumentFrameLocal, reference.Slot, frame.ArgumentLocal);
            }
        }
        if (frame.Converted is not null)
        {
            _valueFrames.Emit(code, new JavaScriptValueFrameEnter(
                frame.Converted, frame.ConvertedFrameLocal, frame.ParameterLocals, export.InteropImports!));
        }
    }
}
