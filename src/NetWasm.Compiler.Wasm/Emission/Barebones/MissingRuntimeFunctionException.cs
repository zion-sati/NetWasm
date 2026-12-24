// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// The method being compiled needs a function of the runtime, which a barebones module does not have.
internal sealed class MissingRuntimeFunctionException(RuntimeImportSymbol symbol) :
    Exception($"a barebones program has no runtime, and this one needs {symbol}")
{
    public RuntimeImportSymbol Symbol { get; } = symbol;
}
