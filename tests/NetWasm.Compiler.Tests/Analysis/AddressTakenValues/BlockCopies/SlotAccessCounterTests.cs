// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies.BlockCopyFixtures;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

// Where a body stores each local, how often it loads it, and which locals have their address taken.
public sealed class SlotAccessCounterTests
{
    private readonly SlotAccessCounter _counter = new();

    [Fact]
    public void CountsTheStoresLoadsAndAddressesOfEachLocal()
    {
        var body = Body([Int32Local, Int32Local, Int32Local], code => code
            .Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Pop)
            .Op(CilOperation.LoadInt32, 2).Local(CilOperation.StoreLocal, 1)
            .Local(CilOperation.LoadLocalAddress, 2).Op(CilOperation.Pop)
            .Return());

        var accesses = _counter.Count(body.Instructions);

        Assert.Equal([1, 7], accesses.Stores[1]);
        Assert.False(accesses.Stores.ContainsKey(0));
        Assert.Equal(2, accesses.Loads[0]);
        Assert.False(accesses.Loads.ContainsKey(1));
        Assert.Equal([2], accesses.Addressed);
    }

    [Fact]
    public void CountsNothingInABodyThatUsesNoLocals()
    {
        var accesses = _counter.Count(Body([Int32Local], code => code.Return()).Instructions);

        Assert.Empty(accesses.Stores);
        Assert.Empty(accesses.Loads);
        Assert.Empty(accesses.Addressed);
    }
}
