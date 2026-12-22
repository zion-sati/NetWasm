// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;

internal sealed class ScaledOffsetEmitter(ITargetLayout layouts, IAddressInstructionEmitter addresses) : IScaledOffsetEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Emit(IWasmInstructionWriter code, int offsetLocal, int elementSize)
    {
        AddressCode.Get(code, offsetLocal);
        if (_layouts.Target.UsesMemory64)
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64ExtendI32Unsigned));
        }
        _addresses.Emit(code, elementSize);
        code.Write(WasmInstruction.NoOperand(_layouts.Target.UsesMemory64
            ? WasmOpcodes.I64Multiply : WasmOpcodes.I32Multiply));
        _addresses.Emit(code, AddressOperation.Add);
    }
}
