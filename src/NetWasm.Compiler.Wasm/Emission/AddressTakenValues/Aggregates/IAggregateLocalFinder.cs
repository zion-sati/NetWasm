// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal interface IAggregateLocalFinder
{
    // The aggregate locals whose address the method takes and whose values may live in lanes, by local index.
    Dictionary<int, AddressTakenAggregateLocalPlan> Find(StructuredMethod method);
}
