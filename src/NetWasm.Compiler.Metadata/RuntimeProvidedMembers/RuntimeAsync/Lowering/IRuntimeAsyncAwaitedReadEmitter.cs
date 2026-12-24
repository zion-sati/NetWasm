// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncAwaitedReadEmitter
{
    // Whether a leaf await's awaited value has completed, or its result, by the helper's name.
    ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site, string name);
}
