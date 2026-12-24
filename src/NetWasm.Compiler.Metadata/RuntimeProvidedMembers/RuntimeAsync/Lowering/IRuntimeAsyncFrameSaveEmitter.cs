// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncFrameSaveEmitter
{
    // Stores what the suspension keeps into the frame's slots.
    ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, RuntimeAsyncFrameSlots frames, CilBodyLocal frame);
}
