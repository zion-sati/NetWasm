// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal interface IOutlineOpenerChecker
{
    // Fails a region at an instruction that opens a construct with parameters or several results, or a try_table that
    // catches into a construct outside the region.
    void Check(WasmBody body, WasmOutlineRegion region, TailRegionBounds bounds, int instruction);
}
