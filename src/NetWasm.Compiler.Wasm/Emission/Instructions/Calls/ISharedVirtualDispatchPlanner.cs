// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal interface ISharedVirtualDispatchPlanner
{
    // Each declaration that a sharing site calls, with the union of those sites' targets, one per receiver type, in
    // declaration order.
    ImmutableArray<SharedVirtualDispatchPlan> Plan(IEnumerable<DispatchCallSiteModel> sites);
}
