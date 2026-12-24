// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal interface IOutlineBranchReader
{
    // Adds to exits the depths of the constructs outside the region that the branch goes to, and says whether it
    // returns from the body; fails a branch out that the region's function cannot make.
    bool Read(WasmBody body, WasmOutlineRegion region, TailRegionBounds bounds, int instruction, ISet<int> exits);
}
