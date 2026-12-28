// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Cli.Artifacts;

/// <summary>
/// Leaves out what an edit did not change and the last build or edit left in place: a large program has 100 MB of names, and
/// most edits only change code.
/// </summary>
internal sealed class ChangedSymbolSidecarSelector(ICompilerSymbolSidecarSelector sidecars, IPlacedSymbolChecker placed) : ICompilerSymbolSidecarSelector
{
    private readonly ICompilerSymbolSidecarSelector _sidecars = sidecars ?? throw new ArgumentNullException(nameof(sidecars));
    private readonly IPlacedSymbolChecker _placed = placed ?? throw new ArgumentNullException(nameof(placed));

    public CompilerSymbolSidecars Select(CompilerArtifactWriteRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var all = _sidecars.Select(request);
        return request.SymbolsInPlace is { } last ? new(Changed(all.Type, last.Type), Changed(all.Method, last.Method)) : all;
    }

    // What the last compile had need not be in place: a build can have failed after it.
    private CompilerSymbolSidecar? Changed(CompilerSymbolSidecar? sidecar, string? last) =>
        sidecar is { Artifact: { IsUnchanged: true } artifact } && last is not null && _placed.Check(last, artifact) ? null : sidecar;
}
