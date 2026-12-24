// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncContextRestoreEmitter
{
    // Restores the caller's contexts through the named helper, unless the program never changed one.
    ImmutableArray<CilBodyElement> Emit(RuntimeAsyncLocals locals, string helper);
}
