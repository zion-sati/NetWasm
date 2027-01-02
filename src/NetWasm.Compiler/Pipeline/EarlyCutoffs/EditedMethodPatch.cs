// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>
/// The written methods' functions: new bodies for the last compile's, by their index among its defined functions, and those
/// to add after its last.
/// </summary>
internal sealed record EditedMethodPatch(IReadOnlyDictionary<int, byte[]> Bodies, PatchContent Content)
{
    public ImmutableArray<AppendedModuleFunction> Appended { get; init; } = [];

    // Those of them that have no slot yet in the last compile's facts.
    public ImmutableArray<int> Slotted { get; init; } = [];

    // The encoded types that calls in those functions name and the module lacks.
    public ImmutableArray<byte[]> CallTypes { get; init; } = [];

    // What the edits since the last full compile added, this one's included; none where a patch adds nothing.
    public PatchLedger? Ledger { get; init; }
}
