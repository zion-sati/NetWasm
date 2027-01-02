// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class NullableFrameStoreEmitter(
    IAddressInstructionEmitter addresses,
    IValueLayoutProvider values,
    INullableStoreEmitter nullableStores) : INullableFrameStoreEmitter
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly INullableStoreEmitter _nullableStores = nullableStores ?? throw new ArgumentNullException(nameof(nullableStores));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int frameOffset, int sourceLocal,
        CliTypeIdentity nullableType, CliTypeIdentity underlyingType)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(nullableType);
        ArgumentNullException.ThrowIfNull(underlyingType);
        var size = _values.GetValueLayout(nullableType).Size;
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)context.ValueFrame)));
        _addresses.Emit(code, frameOffset);
        _addresses.Emit(code, AddressOperation.Add);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ObjectTemporary)));
        if (!SmallBlockEmitter.TryEmitKnownSizeZero(code, context.ObjectTemporary, size, inlinesSmallBlocks: false))
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)context.ObjectTemporary)));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(0)));
            _addresses.Emit(code, size);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Prefixed,
                WasmInstructionOperand.PrefixedPair(WasmOpcodes.MemoryFill, 0)));
        }

        _nullableStores.Emit(code, context, writer => writer.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)context.ObjectTemporary))), sourceLocal, underlyingType);
    }
}
