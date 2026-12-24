// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal interface ITailRegionBoundsReader
{
    // Where the region lies; fails one that ends outside the body or its block, or falls through anywhere but into its
    // block's end.
    TailRegionBounds Read(WasmBody body, WasmOutlineRegion region);
}
