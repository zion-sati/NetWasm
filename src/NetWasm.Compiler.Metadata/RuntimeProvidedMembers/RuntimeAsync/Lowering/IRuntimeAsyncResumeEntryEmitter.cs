// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncResumeEntryEmitter
{
    // Where the body starts, or for a resumed call, its frame and state taken back and the dispatch to its resume point.
    ImmutableArray<CilBodyElement> Emit(
        RuntimeAsyncLocals locals,
        RuntimeAsyncFrameSlots? frames,
        CilBodyLocal? frame,
        RuntimeAsyncRoutes routes,
        CilBodyLabel start);
}
