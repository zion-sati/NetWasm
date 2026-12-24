// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IReplaceableAllocationFinder
{
    // The allocations a body stores straight into a local whose constructor and class allow replacing them, in order.
    // Instructions at the offsets in entries are reached other than by falling through.
    IReadOnlyList<ReplaceableAllocation> Find(CilMethodBody body, IReadOnlySet<int> entries);
}
