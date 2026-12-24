// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncHandlerSkipEmitter
{
    // What a handler or filter does first so that a throw from an await's suspension code passes it by.
    ImmutableArray<CilBodyElement> Emit(RuntimeAsyncHandlerSkip skip, CilBodyLocal suspending);
}
