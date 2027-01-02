// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal sealed class AsyncExportUnwindEmitter(
    ITargetLayout layouts,
    IRuntimeImportCallEmitter runtime,
    IExceptionPayloadBlockEmitter exceptions) : IAsyncExportUnwindEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    private readonly IExceptionPayloadBlockEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, Action emitBody)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(export);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(emitBody);
        var exceptionFrame = WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.ExceptionFrameLocal));
        // The exception frame marks the arenas as the host call found them. A
        // C# exception rewinds every frame the call left behind and goes on. JavaScript's own exceptions pass: the
        // one that ends the program leaves the frames of the code it ends.
        ManagedMemoryEmitter.EmitAddressConstant(code, _layouts.Target, 0);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
        _runtime.Emit(code, RuntimeImportSymbol.ExceptionFrameEnter, export.RuntimeImports);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)frame.ExceptionFrameLocal)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _exceptions.Emit(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.TryTable, WasmInstructionOperand.TryTableCatch(WasmOpcodes.EmptyBlockType, 0, 0)));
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
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Throw, WasmInstructionOperand.Unsigned(0)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
