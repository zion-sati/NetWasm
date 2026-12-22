// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

// Where a region that moves lies: its depth in the body, the construct open at each depth around it, outermost first,
// whether one of those is a try_table or a legacy try, and whether its last instruction falls into its block's end.
internal sealed record TailRegionBounds(int Depth, int[] Around, bool UnderTry, bool FallsThrough);
