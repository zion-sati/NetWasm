// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaLivenessFinderTests
{
    // Lane 0 is read after the join, lane 4 is written on the way there.
    [Fact]
    public void KeepsALaneLiveFromItsReadBackToItsWrite()
    {
        var inputs = Inputs([Lane(0), Lane(4)],
            [Access(2, 4, writes: true), Access(6, 0, writes: false), Access(7, 4, writes: false)]);

        var live = new AggregateSsaLivenessFinder().Find(Graph(Diamond()), inputs);

        Assert.Equal([Lane(0)], live[Id(1)]);
        Assert.Equal([0, 4], live[Id(2)].Select(lane => lane.ByteOffset).Order());
        Assert.Equal([0, 4], live[Id(3)].Select(lane => lane.ByteOffset).Order());
    }

    // A call reads every lane it stores; a reload defines them for what follows. A write before a
    // read in one block leaves the lane dead on entry.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CountsACallsStoresAsReadsAndItsReloadsAsWrites(bool reload)
    {
        var inputs = Inputs([Lane(0), Lane(4)], [Access(2, 4, writes: true), Access(5, 0, writes: false)],
            [Call(3, reload)]);

        var live = new AggregateSsaLivenessFinder().Find(Graph(Loop()), inputs);

        Assert.Equal([Lane(0)], live[Id(1)]);
        Assert.Equal([Lane(0)], live[Id(2)]);
        Assert.Equal([Lane(0)], live[Id(0)]);
    }

    // A read after the reload takes the reloaded value, so the lane need not live on entry.
    [Fact]
    public void LeavesALaneDeadWhereItIsRewrittenBeforeEveryRead()
    {
        var inputs = Inputs([Lane(0)], [Access(0, 0, writes: true), Access(5, 0, writes: false)]);

        var live = new AggregateSsaLivenessFinder().Find(Graph(Loop()), inputs);

        Assert.Empty(live[Id(0)]);
        Assert.Equal([Lane(0)], live[Id(2)]);
    }
}
