// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal interface ISlottedCallRewriter
{
    // Writes a function body with its size before it, as the code section holds it, calling slotted functions through
    // the table.
    void Rewrite(byte[] module, WasmMergeRange body, SlottedCalls calls, WasmMergeSink code);
}
