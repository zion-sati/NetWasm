// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface ILocalOriginFinder
{
    // Where the object the local holds before an instruction of the block comes from, or null for none or an older one.
    LocalOrigin? Find(IReadOnlyDictionary<int, ObjectStores> stores, int block, int before, int local);
}
