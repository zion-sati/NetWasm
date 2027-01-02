// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Expansion;

// Each boundary maps to where its instruction landed: inlined code stays inside the region of the call it replaces, and a
// callee's own regions stay around the code they held.
internal sealed class ExceptionRegionRemapper(IInstructionOffsetResolver landings) : IExceptionRegionRemapper
{
    private readonly IInstructionOffsetResolver _landings = landings ?? throw new ArgumentNullException(nameof(landings));

    public CilExceptionRegion Remap(CilExceptionRegion region, IReadOnlyDictionary<int, int> offsets)
    {
        ArgumentNullException.ThrowIfNull(region);
        var tryOffset = _landings.Resolve(region.TryOffset, offsets);
        var handlerOffset = _landings.Resolve(region.HandlerOffset, offsets);
        return region with
        {
            TryOffset = tryOffset,
            TryLength = _landings.Resolve(region.TryOffset + region.TryLength, offsets) - tryOffset,
            HandlerOffset = handlerOffset,
            HandlerLength = _landings.Resolve(region.HandlerOffset + region.HandlerLength, offsets) - handlerOffset,
            FilterOffset = region.FilterOffset is { } filter ? _landings.Resolve(filter, offsets) : null,
        };
    }
}
