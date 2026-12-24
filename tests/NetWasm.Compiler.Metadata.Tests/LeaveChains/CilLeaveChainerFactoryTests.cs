// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class CilLeaveChainerFactoryTests
{
    [Fact]
    public void ComposesTheChainerThatChainsALeaveOutOfTwoBlocks()
    {
        var chained = CilLeaveChainerFactory.Create().Chain(Nested, NestedRegions);

        Assert.True(chained.Changed);
        Assert.Equal(
            [CilOperation.Nop, CilOperation.Leave, CilOperation.Pop, CilOperation.Leave, CilOperation.Leave,
                CilOperation.EndFinally, CilOperation.Return],
            chained.Instructions.Select(instruction => instruction.Operation));
        Assert.Equal(
            [(0, 2, 2, 2), (0, 5, 5, 1)],
            chained.ExceptionRegions.Select(region => (region.TryOffset, region.TryLength, region.HandlerOffset, region.HandlerLength)));
    }

    [Fact]
    public void ComposesTheChainerThatKeepsLeavesThroughAScopePassedTowardsTwoTargets()
    {
        var chained = CilLeaveChainerFactory.Create().Chain(TwoTargets, TwoTargetsRegions);

        Assert.False(chained.Changed);
    }

    [Fact]
    public void ComposesTheChainerThatKeepsLeavesThatWouldHopOverALaterGroup()
    {
        var chained = CilLeaveChainerFactory.Create().Chain(LaterGroup, LaterGroupRegions);

        Assert.False(chained.Changed);
    }
}
