// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

// Bodies of nops with regions, one offset an instruction, for the zone tests.
internal static class ZoneBodies
{
    internal static CilMethodBody Nops(int count, params CilExceptionRegion[] regions) =>
        Body(CliValueKind.Void, 1, [], [.. Enumerable.Range(0, count).Select(static offset => I(offset, CilOperation.Nop))])
            with
        { ExceptionRegions = [.. regions] };

    internal static CilExceptionRegion Region(CilExceptionRegionKind kind, int tryOffset, int tryLength, int handlerOffset,
        int handlerLength, int? filterOffset = null) => new(kind, tryOffset, tryLength, handlerOffset, handlerLength,
        kind == CilExceptionRegionKind.Catch ? TypeKey : null, filterOffset);
}
