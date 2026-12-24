// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncResultTakeEmitter
{
    // The await's result, or its exception, once it has completed.
    ImmutableArray<CilBodyElement> Emit(RuntimeAsyncSite site);
}
