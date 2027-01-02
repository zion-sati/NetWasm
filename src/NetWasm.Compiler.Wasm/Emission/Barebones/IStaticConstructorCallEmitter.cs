// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Calls a type's static constructor from the function that runs it once.
internal interface IStaticConstructorCallEmitter
{
    void Emit(IWasmInstructionWriter code, int constructor);
}
