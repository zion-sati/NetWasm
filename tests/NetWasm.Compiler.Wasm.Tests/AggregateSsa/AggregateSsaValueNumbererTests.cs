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

public sealed class AggregateSsaValueNumbererTests
{
    // Initial values first, in lane order, then the merges, the stores and the reloads.
    [Fact]
    public void NumbersEveryDefinitionOnce()
    {
        var graph = Graph(Diamond());
        var inputs = Inputs([Lane(0), Lane(4)],
            [Access(4, 4, writes: true, block: 2), Access(2, 0, writes: true, block: 1), Access(6, 0, writes: false)],
            [Call(7, reload: true)]);
        var live = new Dictionary<ControlFlow.Structured.StructuredBlockId, ImmutableHashSet<ManagedAggregateSsaLane>>
        {
            [Id(0)] = [Lane(0)],
            [Id(1)] = [Lane(0)],
            [Id(2)] = [Lane(0)],
            [Id(3)] = [Lane(4), Lane(0)],
        };

        var values = new AggregateSsaValueNumberer().Number(graph, inputs, live);

        Assert.Equal(Value(0), values.InitialValues[Lane(0)]);
        Assert.Equal(Value(1), values.InitialValues[Lane(4)]);
        Assert.Equal(Value(2), values.PhiValues[(Id(3), Lane(0))]);
        Assert.Equal(Value(3), values.PhiValues[(Id(3), Lane(4))]);
        Assert.Equal(2, values.PhiValues.Count);
        Assert.Equal(Value(4), values.StoreValues[(2, Lane(0))]);
        Assert.Equal(Value(5), values.StoreValues[(4, Lane(4))]);
        Assert.Equal(Value(6), values.StoreValues[(7, Lane(0))]);
        Assert.Equal(Value(7), values.StoreValues[(7, Lane(4))]);
        Assert.Equal(Enumerable.Range(0, 8), values.Definitions.Select(definition => definition.Value.Id).Order());
        var reload = Assert.Single(values.Definitions, definition => definition.Value == Value(7));
        Assert.Equal((ManagedAggregateSsaDefinitionKind.Reload, Id(3), (int?)7),
            (reload.Kind, reload.Block, reload.InstructionOffset));
    }
}
