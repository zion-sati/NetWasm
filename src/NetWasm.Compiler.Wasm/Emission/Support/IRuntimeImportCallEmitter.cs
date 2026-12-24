// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Support;

internal interface IRuntimeImportCallEmitter
{
    // Calls the runtime function at the index it has among the module's selected imports.
    void Emit(IWasmInstructionWriter code, RuntimeImportSymbol symbol, RuntimeImportSelection selection);
}
