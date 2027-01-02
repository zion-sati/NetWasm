// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>Every region: the compile lays out the exception metadata once, for all methods.</summary>
internal sealed class ContributedExceptionRegionReader : IContributedExceptionRegionReader
{
    public ImmutableArray<CilExceptionRegion> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.ExceptionRegions;
    }
}
