// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncNestedRunFinder
{
    // By start offset, the protected blocks that start where an enclosing one does but hold fewer of its awaits.
    ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> Find(
        CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites, ImmutableArray<RuntimeAsyncPoint> points);
}
