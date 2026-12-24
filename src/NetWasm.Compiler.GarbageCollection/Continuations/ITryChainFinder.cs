// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal interface ITryChainFinder
{
    // For each origin offset, the regions whose try holds it, innermost first (shortest try, then the later start, then
    // the order the regions are declared in).
    IReadOnlyDictionary<int, int[]> Find(ImmutableArray<CilExceptionRegion> regions, IReadOnlySet<int> origins);
}
