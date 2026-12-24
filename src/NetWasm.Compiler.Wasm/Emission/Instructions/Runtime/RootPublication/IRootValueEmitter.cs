// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IRootValueEmitter
{
    // The value a slot publishes: a promoted lane, the source's own value, or null where the slot holds no source.
    void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, RootSource? source);
}
