// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>None: an edit of a compile that may append gives the regions it changes metadata of their own.</summary>
internal sealed class NoContributedExceptionRegions : IContributedExceptionRegionReader
{
    public ImmutableArray<CilExceptionRegion> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return [];
    }
}
