// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Instructions;

internal sealed class RuntimeThrowEmitter(
    IImplicitExceptionEmitter exceptions,
    IFilterEnvironmentRootEmitter filterEnvironmentRoots,
    IAddressInstructionEmitter addresses) : IThrowEmitter
{
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));
    private readonly IFilterEnvironmentRootEmitter _filterEnvironmentRoots =
        filterEnvironmentRoots ?? throw new ArgumentNullException(nameof(filterEnvironmentRoots));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int exceptionLocal)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(exceptionLocal))));
        _addresses.Emit(code, AddressOperation.EqualZero);
        var throwFunction = context.ManagedThrowFunction;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        _exceptions.Emit(code, ManagedExceptionKind.NullReference, throwFunction);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        _filterEnvironmentRoots.Emit(code, context);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)(exceptionLocal))));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)throwFunction.Value)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
    }
}
