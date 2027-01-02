// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>Static data from an address on.</summary>
internal readonly record struct DataRange(int Address, int Length)
{
    public int End => Address + Length;
}
