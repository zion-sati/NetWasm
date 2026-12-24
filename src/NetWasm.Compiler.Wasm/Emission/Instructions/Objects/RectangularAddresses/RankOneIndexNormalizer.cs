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

internal sealed class RankOneIndexNormalizer(IRuntimeImportResolver runtimeImports) : IRankOneIndexNormalizer
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    // A rank one array may be an SZARRAY or a true rank one ARRAY, which only the runtime tells apart.
    public void Emit(IWasmInstructionWriter code, int arrayLocal, int indexLocal)
    {
        AddressCode.Get(code, indexLocal);
        AddressCode.Get(code, arrayLocal);
        AddressCode.WriteI32(code, 0);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(RuntimeImportSymbol.ArrayGetLowerBound))));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Subtract));
        AddressCode.Set(code, indexLocal);
    }
}
