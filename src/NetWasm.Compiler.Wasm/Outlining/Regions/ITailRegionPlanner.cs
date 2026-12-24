// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal interface ITailRegionPlanner
{
    // How the region moves into a function of its own; fails one that cannot move as it is.
    WasmOutlinePlan Plan(OutlineBodyState state, WasmOutlineRegion region);
}
