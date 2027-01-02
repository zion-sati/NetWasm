// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IBlockOriginFinder
{
    // Where the object a local holds at the start of a block comes from, on each way there.
    ImmutableArray<LocalOrigin?> Find(ObjectReplacementMethod method, IReadOnlyDictionary<int, ObjectStores> stores, BlockLocal start);
}
