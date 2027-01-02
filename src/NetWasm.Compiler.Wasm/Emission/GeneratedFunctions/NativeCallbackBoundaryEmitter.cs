// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Traps before the runtime is initialized, and reports an exception that leaves the callback to the runtime.
internal sealed class NativeCallbackBoundaryEmitter(
    IAddressInstructionEmitter addresses,
    IUnhandledExceptionBoundaryEmitter unhandledExceptions) : INativeCallbackBoundaryEmitter
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IUnhandledExceptionBoundaryEmitter _unhandledExceptions =
        unhandledExceptions ?? throw new ArgumentNullException(nameof(unhandledExceptions));

    public void Emit(IWasmInstructionWriter code, NativeCallbackBoundary boundary, Action emitBody)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(boundary);
        ArgumentNullException.ThrowIfNull(emitBody);
        var readinessAddress = boundary.ModuleData.NativeCallbackReadinessAddress ??
            throw new InvalidOperationException(
                "Native callback emission requires a planned readiness word.");
        _addresses.Emit(code, readinessAddress);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

        _unhandledExceptions.Emit(
            code,
            new(boundary.RuntimeImports, boundary.FirstLocal, boundary.ResultType, boundary.ResultLocal, WithinProgram: true),
            emitBody);
    }
}
