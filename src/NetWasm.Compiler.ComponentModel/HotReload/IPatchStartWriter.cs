// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal interface IPatchStartWriter
{
    // Writes the body, with its size before it, of the function a patch starts with, which makes the calls in their order,
    // each through its function's slot, and then clears the data only they read.
    void Write(ImmutableArray<PatchStartCall> calls, ImmutableArray<DataSegment> read, SlottedCalls slots, bool memory64, WasmMergeSink code);
}
