// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

internal interface IOutlineDropChecker
{
    // Fails a region whose leading instructions are not calls the body can drop.
    void Check(WasmBody body, WasmOutlineRegion region, Func<uint, bool> takesAndReturnsNothing);
}
