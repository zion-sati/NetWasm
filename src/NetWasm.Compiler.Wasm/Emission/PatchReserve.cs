// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission;

/// <summary>
/// What a module sets aside for the patches of a running program: static data after its own and type IDs above its own.
/// </summary>
public sealed record PatchReserve(int DataBytes, int TypeIds)
{
    public static PatchReserve None { get; } = new(0, 0);

    /// <summary>A hot-reload build's. A patch that needs more than is left reloads the program.</summary>
    public static PatchReserve HotReload { get; } = new(1024 * 1024, 4096);
}
