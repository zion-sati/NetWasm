// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncSiteLocalAssigner
{
    // Gives each await the locals it holds its awaited and spilled values in.
    RuntimeAsyncSiteLocals Assign(ImmutableArray<RuntimeAsyncSite> sites);
}
