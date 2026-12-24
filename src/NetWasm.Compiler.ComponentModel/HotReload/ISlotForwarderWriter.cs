// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal interface ISlotForwarderWriter
{
    // Writes the body, with its size before it, of a function of the slotted function's type that calls its slot.
    void Write(WasmMergeModule module, uint function, SlottedCalls calls, WasmMergeSink code);
}
