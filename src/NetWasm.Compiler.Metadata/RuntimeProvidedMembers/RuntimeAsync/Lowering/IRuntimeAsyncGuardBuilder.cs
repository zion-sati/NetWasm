// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncGuardBuilder
{
    // The activation's guard: how it takes its call mode and the catch over its body.
    RuntimeAsyncGuard Build(RuntimeAsyncMethod method, RuntimeAsyncLocals locals, RuntimeAsyncExits exits, bool neverSuspends);
}
