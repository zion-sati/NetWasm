// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Outlining.Regions;

// Why a region cannot move as it is.
internal static class OutlineFailure
{
    public static InvalidOperationException Of(WasmOutlineRegion region, string why) =>
        new($"The region from instruction {region.Start} to {region.End} cannot be outlined: it {why}.");
}
