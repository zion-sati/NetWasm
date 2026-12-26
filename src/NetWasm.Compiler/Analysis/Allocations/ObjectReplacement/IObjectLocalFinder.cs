// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectLocalFinder
{
    // The locals that hold the allocations' objects: the ones they are stored in and those locals' copies.
    IReadOnlySet<int> Find(ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations);
}
