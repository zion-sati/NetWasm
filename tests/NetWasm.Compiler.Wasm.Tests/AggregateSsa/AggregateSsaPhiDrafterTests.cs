// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaPhiDrafterTests
{
    [Fact]
    public void GivesEachMergeTheValueEveryPredecessorLeavesWith()
    {
        var values = new AggregateSsaValues(State((0, 0), (4, 1)),
            new[] { ((Id(3), Lane(4)), Value(3)), ((Id(3), Lane(0)), Value(2)) }
                .ToImmutableDictionary(pair => pair.Item1, pair => pair.Item2),
            ImmutableDictionary<(int, ManagedAggregateSsaLane), ManagedAggregateSsaValue>.Empty, []);
        var exits = States((0, State((0, 0), (4, 1))), (1, State((0, 5), (4, 6))), (2, State((0, 7), (4, 8))));

        var phis = new AggregateSsaPhiDrafter().Draft(Graph(Diamond()), values, exits);

        Assert.Equal([Value(2), Value(3)], phis.Select(phi => phi.Result));
        Assert.Equal((Value(5), Value(7)), (phis[0].Incoming[Id(1)], phis[0].Incoming[Id(2)]));
        Assert.Equal((Value(6), Value(8)), (phis[1].Incoming[Id(1)], phis[1].Incoming[Id(2)]));
    }
}
