// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.StackTraces;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class KeptSymbolNamer(
    IStackTraceSourceLocationReader sourceLocations,
    ISymbolNumbererSelector numberers,
    ISymbolRenamingPlanner renamings) : IKeptSymbolNamer
{
    private readonly IStackTraceSourceLocationReader _sourceLocations = sourceLocations ?? throw new ArgumentNullException(nameof(sourceLocations));
    private readonly ISymbolNumbererSelector _numberers = numberers ?? throw new ArgumentNullException(nameof(numberers));
    private readonly ISymbolRenamingPlanner _renamings = renamings ?? throw new ArgumentNullException(nameof(renamings));

    // Where a line moved, the method-symbols sidecar names it again and the build ID is taken again over the names, as a
    // full compile does.
    public CutoffFinding<KeptSymbolNames> Name(EarlyCutoffRequest request, KeptCompilation kept, IMethodRepository methods,
        ISymbolFormatter symbols, IReadOnlyCollection<EntityKey> edited, WrittenMethods written)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(written);
        if (!request.Options.EmitStackTrace) return new KeptSymbolNames(SymbolRenaming.None(kept.Facts), null);
        if (!_numberers.Select(kept.Facts.PatchLedger).Number(new(kept,
            _sourceLocations.Read(request.Metadata, request.Options), edited, request.Inputs.Changes)
        { Appended = [.. written.Appended.Values] }, methods, symbols).Holds(out var stackTraces, out var other))
        {
            return CutoffFinding<KeptSymbolNames>.Blocked(other);
        }
        return _renamings.Plan(kept.Facts, stackTraces.Symbols) is { } renaming
            ? new KeptSymbolNames(renaming, stackTraces)
            : CutoffFinding<KeptSymbolNames>.Blocked(
                "the stack-trace lines moved, and the last compile kept no sidecars or digest to take its build ID again");
    }
}
