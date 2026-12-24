// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.Barebones;

internal interface IBarebonesLibraryLinker
{
    // The emitted module, with the native libraries it calls linked into it.
    byte[] Link(WasmModuleEmissionResult emitted, CompilerOptions options);
}
