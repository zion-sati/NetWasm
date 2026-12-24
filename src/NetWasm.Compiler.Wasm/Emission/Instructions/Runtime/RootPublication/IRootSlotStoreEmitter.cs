// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IRootSlotStoreEmitter
{
    // One slot of the root frame: the source's value, or null where the slot holds no source.
    void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int slot, RootSource? source);
}
