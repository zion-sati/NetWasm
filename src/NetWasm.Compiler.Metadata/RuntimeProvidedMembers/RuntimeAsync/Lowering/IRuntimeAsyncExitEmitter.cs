// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncExitEmitter
{
    // The catch and the body's exits.
    ImmutableArray<CilBodyElement> Emit(
        RuntimeAsyncMethod method,
        RuntimeAsyncLocals locals,
        RuntimeAsyncExits exits,
        RuntimeAsyncGuard guard,
        bool neverSuspends);
}
