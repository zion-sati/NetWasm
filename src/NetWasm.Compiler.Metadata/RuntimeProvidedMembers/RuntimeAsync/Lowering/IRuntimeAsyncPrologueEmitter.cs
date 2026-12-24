// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncPrologueEmitter
{
    // What runs before the protected block: the locals' starting values, the call mode and the contexts the exits restore.
    ImmutableArray<CilBodyElement> Emit(
        RuntimeAsyncLocals locals,
        CilBodyLocal? frame,
        ImmutableArray<CilBodyElement> takesMode,
        CilBodyLabel tryStart);
}
