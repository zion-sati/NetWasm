// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The edited methods' new function bodies, by their index among the last compile's defined functions.</summary>
internal sealed record EditedMethodPatch(IReadOnlyDictionary<int, byte[]> Bodies, PatchContent Content)
{
    // What the edits since the last full compile added, this one's included; none where a patch adds nothing.
    public PatchLedger? Ledger { get; init; }
}
