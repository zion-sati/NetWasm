// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A body's layout: each branch's target index (-1 for none or one no instruction has), the branches to each index,
// every offset a branch or a block's edge lands on, each instruction's innermost try, filter or handler, and the
// first return, throw or leave at or after each index.
public sealed class MethodBranchLayoutReaderTests
{
    [Fact]
    public void ReadsBranchesLandingsBlocksAndStops()
    {
        // A try with a filter (try 1-3, filter 3-5, handler 5-7) inside a try (0-8) whose catch is 8-10.
        var layout = LayoutOf(
            [Catch(0, 8, 8, 2), new(CilExceptionRegionKind.Filter, 1, 2, 5, 2, null, 3)],
            Op(CilOperation.Nop), Op(CilOperation.Nop), To(CilOperation.Leave, 7), Op(CilOperation.Pop), Op(CilOperation.EndFilter),
            Op(CilOperation.Pop), To(CilOperation.Leave, 7), To(CilOperation.Leave, 11), Op(CilOperation.Pop), To(CilOperation.Leave, 11),
            To(CilOperation.Branch, 99), Op(CilOperation.Return));

        Assert.Equal([-1, -1, 7, -1, -1, -1, 7, 11, -1, 11, -1, -1], layout.Targets);
        Assert.Equal([2, 6], layout.Sources[7]);
        Assert.Equal([7, 9], layout.Sources[11]);
        Assert.Equal(2, layout.Sources.Count);
        Assert.Equal([0, 1, 3, 5, 7, 8, 10, 11, 99], layout.Landings.Order());
        Assert.Equal([0, 1, 2, 2, 3, 3, 4, 4, 5, 6, 6, 7, 8], layout.LandedBefore);
        Assert.Equal(
            [(0, 8), (1, 3), (1, 3), (3, 5), (3, 5), (5, 7), (5, 7), (0, 8), (8, 10), (8, 10), (-1, -1), (-1, -1)],
            layout.Blocks);
        Assert.Equal([2, 2, 2, 6, 6, 6, 6, 7, 9, 9, 11, 11, 12], layout.Stops);
        Assert.Equal(11, layout.Indices[11]);
    }
}
