// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncCallOffsetFinderTests
{
    private readonly RuntimeAsyncCallOffsetFinder _finder = new();

    [Fact]
    public void FindsTheCallsAndConfigurationsTheAwaitsChange()
    {
        var split = new RuntimeAsyncSiteSplit(
            [
                Site(1, 2) with { DirectCallOffset = 0, DroppedOffsets = [1] },
                Site(2, 5) with { VirtualCallOffset = 4 },
            ],
            new Dictionary<int, RuntimeAsyncSite>
            {
                [8] = Site(3, 8) with { DirectCallOffset = 6, DroppedOffsets = [7] },
            });

        var calls = _finder.Find(Body(Steps()), split);

        Assert.Equal([0, 6], calls.Direct.Order());
        Assert.Equal([4], calls.Virtual);
        Assert.Equal([1, 7], calls.Dropped.Order());
        Assert.Empty(calls.ClearsDirect);
    }

    // The filters and handlers of each protected block that holds a direct or a virtual call.
    [Fact]
    public void FindsTheHandlersAThrowFromSuchACallReaches()
    {
        var split = new RuntimeAsyncSiteSplit(
            [Site(1, 1) with { DirectCallOffset = 0 }, Site(2, 5) with { VirtualCallOffset = 4 }],
            new Dictionary<int, RuntimeAsyncSite>());
        var body = Body(Steps(),
            Region(CilExceptionRegionKind.Finally, 0, 2, 9, 1),
            Region(CilExceptionRegionKind.Filter, 4, 2, 11, 1, filter: 10),
            Region(CilExceptionRegionKind.Fault, 2, 2, 8, 1));

        Assert.Equal([9, 10, 11], _finder.Find(body, split).ClearsDirect.Order());
    }

    private static ImmutableArray<CilInstruction> Steps() => [.. Enumerable.Range(0, 12)
        .Select(offset => new CilInstruction(offset, offset + 1, CilOperation.Nop, new CilOperand.None()))];
}
