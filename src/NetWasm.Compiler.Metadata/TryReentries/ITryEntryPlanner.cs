// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal interface ITryEntryPlanner
{
    // The entry points of the entered tries, with entry locals from `localCount` on.
    TryEntryPlan Plan(IReadOnlySet<ExceptionZone> entered, IReadOnlyDictionary<int, TryReentry> reentries, int localCount);
}
