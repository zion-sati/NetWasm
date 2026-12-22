// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.StackTraces;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class KeptSymbolNamer(
    IStackTraceSourceLocationReader sourceLocations,
    ISymbolRenamingPlanner renamings) : IKeptSymbolNamer
{
    private readonly IStackTraceSourceLocationReader _sourceLocations = sourceLocations ?? throw new ArgumentNullException(nameof(sourceLocations));
    private readonly ISymbolRenamingPlanner _renamings = renamings ?? throw new ArgumentNullException(nameof(renamings));

    // The last compile's numbering holds while the sources number the symbols alike. Where a line moved, the
    // method-symbols sidecar names it again and the build ID is taken again over the names, as a full compile does.
    public CutoffFinding<KeptSymbolNames> Name(EarlyCutoffRequest request, KeptCompilation kept, IMethodRepository methods,
        ISymbolFormatter symbols, IReadOnlyCollection<EntityKey> edited)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(kept);
        if (!request.Options.EmitStackTrace) return new KeptSymbolNames(SymbolRenaming.None(kept.Facts), null);
        if (EarlyCutoffStackTraces.Replay(kept.Plans.StackTraces, methods, symbols,
            _sourceLocations.Read(request.Metadata, request.Options), edited) is not { } stackTraces)
        {
            return CutoffFinding<KeptSymbolNames>.Blocked("the stack-trace symbols changed");
        }
        return _renamings.Plan(kept.Facts, stackTraces.Table.Symbols) is { } renaming
            ? new KeptSymbolNames(renaming, stackTraces)
            : CutoffFinding<KeptSymbolNames>.Blocked(
                "the stack-trace lines moved, and the last compile kept no sidecars or digest to take its build ID again");
    }
}
