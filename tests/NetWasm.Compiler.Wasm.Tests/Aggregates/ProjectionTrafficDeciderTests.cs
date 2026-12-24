// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

namespace NetWasm.Compiler.Wasm.Tests.Aggregates;

public sealed class ProjectionTrafficDeciderTests
{
    [Theory]
    [InlineData(4, 2, true)]
    [InlineData(3, 2, false)]
    [InlineData(0, 1, false)]
    public void WantsTwoProjectionsALane(int projections, int lanes, bool expected) =>
        Assert.Equal(expected, new ProjectionTrafficDecider().Decide(projections, lanes));
}
