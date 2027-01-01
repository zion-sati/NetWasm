// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class EmptyFunctionClassifier : IEmptyFunctionClassifier
{
    public bool IsEmpty(WasmFunctionDefinition function)
    {
        ArgumentNullException.ThrowIfNull(function);
        return WasmBodyReader.AtCode(function.Body).Byte() is WasmOpcodes.Return or WasmOpcodes.End;
    }
}
