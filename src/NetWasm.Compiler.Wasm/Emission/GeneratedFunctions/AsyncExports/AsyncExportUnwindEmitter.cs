// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal sealed class AsyncExportUnwindEmitter(ITargetLayout layouts, IRuntimeImportCallEmitter runtime) : IAsyncExportUnwindEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, Action emitBody)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(emitBody);
        var exceptionFrame = WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.ExceptionFrameLocal));
        // The exception frame marks the arenas as the host call found them. A
        // failure rewinds every frame the call left behind and propagates unchanged.
        ManagedMemoryEmitter.EmitAddressConstant(code, _layouts.Target, 0);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
        _runtime.Emit(code, RuntimeImportSymbol.ExceptionFrameEnter, export.RuntimeImports);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)frame.ExceptionFrameLocal)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType((byte)WasmValueType.ExnRef)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.TryTable, WasmInstructionOperand.TryTableCatchAllRef(WasmOpcodes.EmptyBlockType, 0)));
        emitBody();
        // Normal completion leaves the argument frame and skips the handler.
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        if (!frame.References.IsEmpty)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.ArgumentFrameLocal)));
            _runtime.Emit(code, RuntimeImportSymbol.RootFrameLeave, export.RuntimeImports);
        }
        code.Write(exceptionFrame);
        _runtime.Emit(code, RuntimeImportSymbol.ExceptionFrameLeave, export.RuntimeImports);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(exceptionFrame);
        _runtime.Emit(code, RuntimeImportSymbol.ExceptionFrameUnwind, export.RuntimeImports);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.ThrowRef));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
