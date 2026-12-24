// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaLanesTests
{
    // An integer access covers the 4-byte lanes of its bytes; any other names its own.
    [Fact]
    public void ListsTheLanesAnAccessCovers()
    {
        var wide = Access(0, 4, writes: true) with { Size = 8 };
        var named = Access(1, 0, writes: true) with { LaneOffsets = [0, 12] };

        Assert.Equal([Lane(4), Lane(8)], AggregateSsaLanes.Accessed(wide));
        Assert.Equal([Lane(0), Lane(12)], AggregateSsaLanes.Accessed(named));
    }
}
