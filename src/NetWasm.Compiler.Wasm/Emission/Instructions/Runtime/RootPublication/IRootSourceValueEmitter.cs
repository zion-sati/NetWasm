// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IRootSourceValueEmitter
{
    // The reference a root source holds: read where it lives, or through the field offset a source of a held value names.
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, RootSource source);
}
