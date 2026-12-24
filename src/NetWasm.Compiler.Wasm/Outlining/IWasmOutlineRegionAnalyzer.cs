// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Outlining;

internal interface IWasmOutlineRegionAnalyzer
{
    // The plans of a body's regions, in body order. takesAndReturnsNothing says whether a function, by its index, takes
    // and returns nothing, as a dropped call's must.
    ImmutableArray<WasmOutlinePlan> Analyze(
        WasmBody body, ImmutableArray<WasmOutlineRegion> regions, Func<uint, bool> takesAndReturnsNothing);
}
