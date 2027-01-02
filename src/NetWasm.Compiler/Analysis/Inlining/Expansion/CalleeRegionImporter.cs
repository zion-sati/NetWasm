// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// The regions keep their order, inner before outer. They all lie inside whichever of the caller's regions hold the call,
// so the caller's come after them (InlinedBodyBuilder).
internal sealed class CalleeRegionImporter(IExceptionRegionRemapper regions) : ICalleeRegionImporter
{
    private readonly IExceptionRegionRemapper _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public void Import(
        ImmutableArray<CilExceptionRegion> regions, CalleeLocals locals, IReadOnlyDictionary<int, int> offsets, InliningOutput output)
    {
        ArgumentNullException.ThrowIfNull(offsets);
        ArgumentNullException.ThrowIfNull(output);
        foreach (var region in regions)
        {
            output.Regions.Add(_regions.Remap(region, offsets) with
            {
                PassThroughLocal = region.PassThroughLocal is { } local ? local + locals.LocalStart : null,
            });
        }
    }
}
