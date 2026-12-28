// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Analysis.Fusion;

internal interface IAllocationGrouper
{
    // The allocations, those of one class whose objects the same local may hold together, in the order their first ones are in.
    IReadOnlyList<ImmutableArray<ReplaceableAllocation>> Group(ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations);
}
