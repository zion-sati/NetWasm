// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class MethodFrameExitEmitter(
    IRuntimeImportResolver runtimeImports,
    IValueFrameReleaser frames,
    IStackTraceFrameExitEmitter stackTraceFrames,
    ILazyRootFrameEmitter lazyRootFrames) : IMethodFrameExitEmitter
{
    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);

        if (context.FilterEnvironment.RootSlotCount != 0)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)context.FilterRootFrame)));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(RuntimeImportSymbol.RootFrameLeave))));
        }
        if (context.ValueLayout.Size != 0 && context.ValueFrameReferences.Words.IsEmpty)
        {
            frames.Release(code, context.ValueFrame, context.ValueLayout.Size);
        }
        else if (context.ValueLayout.Size != 0)
        {
            // A frame that holds references is on the collector's list, which leaving takes it off.
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)context.ValueFrame)));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(RuntimeImportSymbol.ValueFrameLeaveMapped))));
        }
        if (context.RootSlotCount != 0 && context.LazyRootFrame is not null)
        {
            lazyRootFrames.Emit(code, LazyRootFrameStep.Leave, context);
        }
        else if (context.RootSlotCount != 0)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)context.RootFrame)));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(RuntimeImportSymbol.RootFrameLeave))));
        }
        if (!context.StackTraceMethodId.IsNone && !context.JoinsCallerStackTraceFrame)
        {
            stackTraceFrames.Leave(
                code,
                context.StackTraceMethodId,
                context.RuntimeImportSelection);
        }
    }
}
