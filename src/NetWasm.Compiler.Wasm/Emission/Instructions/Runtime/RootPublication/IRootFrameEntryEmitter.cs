// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal interface IRootFrameEntryEmitter
{
    // A lazy frame: a safepoint that publishes a root enters it first; one that only clears slots clears them only in a
    // frame the method has entered.
    RootFrameEntry Emit(IWasmInstructionWriter code, RootPublicationSite site, StoredRootSlots stored);
}
