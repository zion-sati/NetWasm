// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// A compile's module in its place: as it was emitted for a program that starts by itself, else the running program's with the
/// edit in it.
/// </summary>
internal sealed record PlacedModule(WasmModuleEmissionResult Emission)
{
    // The functions the running program calls through its table and those edits added, all of which a patch may write.
    public ImmutableArray<int> SlottedFunctions { get; init; } = [];

    // What a program that runs takes of the edit; none where it must start again.
    public PatchContent? Content { get; init; }

    // The static constructors that edits gave classes of the running program; none where it starts again.
    public ImmutableArray<GivenStaticConstructor> StaticConstructors { get; init; } = [];

    // What differs from the base with the edit; none where the module is a base.
    public BaseModuleChanges? BaseChanges { get; init; }

    // Why the running program has to start again; null where it takes the edit, and for a program that starts by itself.
    public string? RestartReason { get; init; }

    // How the edit reached the running program, or why it does not; empty for a program that starts by itself.
    public string Account { get; init; } = "";
}
