// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IReplaceableObjectPlanner
{
    // The objects of one type's allocations with all their uses, or null when an object may be reached in a way locals
    // cannot serve.
    ReplaceableObject? Plan(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations);
}
