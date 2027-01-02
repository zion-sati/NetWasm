// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IObjectUseInterruptionDetector
{
    // Whether one of the allocations comes between a use's load of an object and the use's end.
    bool Detect(ImmutableArray<ReplaceableAllocation> allocations, IEnumerable<ObjectUse> uses);
}
