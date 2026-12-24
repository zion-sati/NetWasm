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

public sealed class AggregateSsaUsePlannerTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReadsTheHeldValuesAndStoresTheNewOnes(bool reload)
    {
        var inputs = Inputs([Lane(0), Lane(4)], [Access(2, 0, writes: true), Access(5, 0, writes: false)],
            [Call(3, reload)]);
        var values = new AggregateSsaValues(State((0, 0), (4, 1)),
            ImmutableDictionary<(ControlFlow.Structured.StructuredBlockId, ManagedAggregateSsaLane), ManagedAggregateSsaValue>.Empty,
            new[] { ((2, Lane(0)), Value(2)), ((3, Lane(0)), Value(3)), ((3, Lane(4)), Value(4)) }
                .ToImmutableDictionary(pair => pair.Item1, pair => pair.Item2), []);
        var entries = States((0, State((0, 0), (4, 1))), (1, State((0, 0), (4, 1))), (2, State((0, 7), (4, 1))));

        var uses = new AggregateSsaUsePlanner().Plan(Graph(Loop()), inputs, values, entries);

        Assert.Equal([new(Lane(0), Value(2))], uses.Accesses[2].Writes);
        Assert.Empty(uses.Accesses[2].Reads);
        Assert.Equal([new(Lane(0), Value(7))], uses.Accesses[5].Reads);
        Assert.Empty(uses.Accesses[5].Writes);
        var call = Assert.Single(uses.Materializations);
        Assert.Equal([new(Lane(0), Value(2)), new(Lane(4), Value(1))], call.Values);
        Assert.Equal(reload ? [new(Lane(0), Value(3)), new(Lane(4), Value(4))] : [], call.Reloads);
        Assert.Equal([Id(1)], uses.MaterializationBlocks);
    }
}
