// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// A barebones module has no runtime to import from: code that asks for one of its functions does not compile.
internal sealed class BarebonesRuntimeImports : IRuntimeImportResolver
{
    public int Resolve(RuntimeImportSymbol symbol) => throw new MissingRuntimeFunctionException(symbol);

    public int Resolve(RuntimeImportSymbol symbol, WasmModuleProfile profile) => Resolve(symbol);

    public ImmutableArray<WasmFunctionImport> Resolve(WasmModuleProfile profile) => [];
}
