// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

// What the regions of one body are planned against: the body, each local's local.gets in the whole of it, and whether a
// local counts as written at the instruction a region's walk is at, which each walk clears when it ends.
internal sealed record OutlineBodyState(WasmBody Body, int[] Reads, bool[] Written);
