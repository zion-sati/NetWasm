// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal interface ITailRegionFlowReader
{
    // What the region's instructions past its dropped calls do; fails a region that closes a construct it did not open,
    // holds legacy exception handling, opens a construct with parameters or leaves in a way its function cannot return.
    TailRegionFlow Read(OutlineBodyState state, WasmOutlineRegion region, TailRegionBounds bounds);
}
