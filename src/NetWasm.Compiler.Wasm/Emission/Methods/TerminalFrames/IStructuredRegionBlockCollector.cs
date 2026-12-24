// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal interface IStructuredRegionBlockCollector
{
    // Adds the blocks a region runs; false for a region a plan does not take.
    bool Collect(StructuredRegion region, HashSet<StructuredBlockId> blocks);
}
