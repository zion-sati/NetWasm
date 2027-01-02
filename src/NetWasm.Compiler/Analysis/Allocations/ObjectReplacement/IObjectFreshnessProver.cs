// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectFreshnessProver
{
    // Whether every load of the locals sees the newest of the allocations' objects.
    bool Proves(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations, IReadOnlySet<int> locals,
        ImmutableArray<ObjectUse> uses);
}
