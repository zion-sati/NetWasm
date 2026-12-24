// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;

// The quotient and the remainder are stored to the value frame's temporary, which is the result's address.
internal sealed class DivRemFrameResultEmitter(
    ITargetLayout layouts,
    IValueFrameAddressEmitter addresses,
    IDivRemGuardEmitter guards) : IDivRemFrameResultEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueFrameAddressEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IDivRemGuardEmitter _guards = guards ?? throw new ArgumentNullException(nameof(guards));

    public void Emit(DivRemOperation operation, IWasmInstructionWriter code)
    {
        var request = operation.Request;
        var result = request.Local(0, CliValueKind.ValueType);

        DivRemCode.Get(code, operation.Left);
        DivRemCode.Set(code, operation.SavedLeft);
        _addresses.Emit(
            code,
            request.Instruction.Context,
            request.Instruction.Context.ValueLayout.TemporaryOffsets[
                request.Instruction.Instruction.Offset]);
        DivRemCode.Set(code, result);

        _guards.Emit(operation, code);

        DivRemCode.Get(code, result);
        DivRemCode.Get(code, operation.SavedLeft);
        DivRemCode.Get(code, operation.Right);
        code.Write(WasmInstruction.NoOperand(operation.DivideOpcode));
        ManagedMemoryEmitter.EmitStoreByType(
            code,
            _layouts.Target,
            0,
            operation.Element,
            operation.ElementSize);

        DivRemCode.Get(code, result);
        DivRemCode.Get(code, operation.SavedLeft);
        DivRemCode.Get(code, result);
        ManagedMemoryEmitter.EmitLoadByType(
            code,
            _layouts.Target,
            0,
            operation.Element,
            operation.ElementSize);
        DivRemCode.Get(code, operation.Right);
        code.Write(WasmInstruction.NoOperand(operation.MultiplyOpcode));
        code.Write(WasmInstruction.NoOperand(operation.SubtractOpcode));
        ManagedMemoryEmitter.EmitStoreByType(
            code,
            _layouts.Target,
            operation.ElementSize,
            operation.Element,
            operation.ElementSize);
    }
}
