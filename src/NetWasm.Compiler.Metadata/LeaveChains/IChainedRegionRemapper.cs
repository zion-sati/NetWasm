// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IChainedRegionRemapper
{
    // The regions over the new offsets: a scope's end takes in the leaves added at it for itself and the scopes within it.
    ImmutableArray<CilExceptionRegion> Remap(ImmutableArray<CilExceptionRegion> regions, ChainPlan plan, LeavePlacement placement);
}
