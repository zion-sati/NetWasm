// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Outlining;

// A Strategy for which regions of a body move into functions of their own (WasmFunctionOutliner).
internal interface IWasmOutlineRegionSelector
{
    // The body's regions in body order, none overlapping another. A body is decoded when its instructions are first
    // read, so a selector that can rule a body out from its bytes alone should test them first.
    ImmutableArray<WasmOutlineRegion> Select(WasmBody body);
}
