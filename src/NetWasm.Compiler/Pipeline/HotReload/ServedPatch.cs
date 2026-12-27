// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// What an edit the early cutoff served is to a hot-reload build: what edits added with it, and what a program that runs the last
/// compile's module takes, or why that one has to start again.
/// </summary>
internal sealed record ServedPatch(PatchLedger Ledger)
{
    // The build the edit makes (HotReloadBuild.Id).
    public required string Id { get; init; }

    public PatchContent? Content { get; init; }

    public string? RestartReason { get; init; }

    // What differs from the base with the edit; none where the edit makes a new one.
    public BaseModuleChanges? BaseChanges { get; init; }
}
