// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

// What a region's instructions do. Inputs are the locals it may read before it writes them, Used every local it names,
// Written those it writes, and ReadsInside its local.gets of each local. Exits are the depths of the constructs it
// branches out to; Returns says whether it returns from the body, and TailCalls whether it does so by a tail call.
internal sealed record TailRegionFlow(
    SortedSet<int> Inputs,
    SortedSet<int> Used,
    HashSet<int> Written,
    Dictionary<int, int> ReadsInside,
    SortedSet<int> Exits,
    bool Returns,
    bool TailCalls);
