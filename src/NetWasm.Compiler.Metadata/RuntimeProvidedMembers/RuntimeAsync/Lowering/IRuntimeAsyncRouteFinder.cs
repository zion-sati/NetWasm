// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal interface IRuntimeAsyncRouteFinder
{
    // How the dispatch reaches each await through the points that enclose it.
    RuntimeAsyncRoutes Find(
        ImmutableArray<RuntimeAsyncSite> sites,
        ImmutableArray<RuntimeAsyncPoint> points,
        IReadOnlyDictionary<int, CilBodyLabel> labels);
}
