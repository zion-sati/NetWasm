// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IRegionOriginFinder
{
    // Where the object the local holds at each point of the protected region comes from.
    ImmutableArray<LocalOrigin?> Find(
        ObjectReplacementMethod method, IReadOnlyDictionary<int, ObjectStores> stores, CilExceptionRegion region, int local);
}
