// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncLoopSiteFinderTests
{
    [Fact]
    public void FindsTheAwaitsBetweenABackwardBranchAndItsTarget()
    {
        var body = Body((CilOperation.Nop, null), (CilOperation.Nop, null), (CilOperation.Nop, null), Branch(1),
            (CilOperation.Nop, null), Branch(6), (CilOperation.Nop, null), Branch(6), (CilOperation.Return, null));

        var inside = new RuntimeAsyncLoopSiteFinder().Find(body,
            [Site(1, 0), Site(2, 2), Site(3, 4), Site(4, 6), Site(5, 8)]);

        Assert.Equal([2, 6], inside.Order());
    }

    private static (CilOperation, CilOperand?) Branch(int target) =>
        (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(target));
}
