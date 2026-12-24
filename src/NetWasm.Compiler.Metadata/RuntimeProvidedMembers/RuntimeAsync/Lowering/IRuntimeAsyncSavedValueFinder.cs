// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncSavedValueFinder
{
    // Gives each await the values its suspension keeps.
    ImmutableArray<RuntimeAsyncSite> Find(
        RuntimeAsyncMethod method,
        CilMethodBody body,
        IReadOnlyList<CilBodyLocal> locals,
        ImmutableArray<RuntimeAsyncSite> sites);
}
