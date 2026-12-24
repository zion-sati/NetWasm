// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaPlanAssemblerTests
{
    private readonly Parts _parts = new();

    // A value a dropped phi defined is read as the value it stood for, and its definition goes.
    [Fact]
    public void ReplacesTheDroppedValuesThroughoutThePlan()
    {
        var access = Access(2, 0, writes: false);
        var values = new AggregateSsaValues(State((0, 0)),
            ImmutableDictionary<(ControlFlow.Structured.StructuredBlockId, ManagedAggregateSsaLane), ManagedAggregateSsaValue>.Empty,
            ImmutableDictionary<(int, ManagedAggregateSsaLane), ManagedAggregateSsaValue>.Empty,
            [Definition(5), Definition(0), Definition(3)]);
        var uses = new AggregateSsaUses(
            ImmutableDictionary<int, ManagedAggregateSsaAccess>.Empty.Add(2, new(access, [new(Lane(0), Value(5))], [new(Lane(0), Value(5))])),
            [new(Call(1), [new(Lane(0), Value(5))]) { Reloads = [new(Lane(0), Value(5))] }], [Id(0)]);
        var phis = new AggregateSsaPhis([], new Dictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue> { [Value(5)] = Value(3) });
        var kept = new ManagedAggregateRootDependency(1, default, new(Pair, 0, access.Address.Type), ManagedAggregateRootSetKind.Ordinary);
        var dropped = kept with { Address = kept.Address with { Storage = Other } };
        var storages = ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage>.Empty.Add(Pair, Storage(Pair));
        var graph = Graph(Diamond());

        var plan = new AggregateSsaPlanAssembler(_parts, _parts)
            .Assemble(new(graph, storages, [Lane(0)], values, uses, phis, [kept, dropped]));

        Assert.Same(storages, plan.Storages);
        Assert.Equal([Lane(0)], plan.Lanes);
        Assert.Same(values.InitialValues, plan.InitialValues);
        Assert.Equal([Value(0), Value(3)], plan.Definitions.Select(definition => definition.Value));
        Assert.Equal(Value(3), plan.Accesses[2].Reads[0].Value);
        Assert.Equal(Value(3), plan.Accesses[2].Writes[0].Value);
        Assert.Equal(_parts.Copies, plan.EdgeCopies);
        Assert.Equal(_parts.Kept, plan.Materializations);
        Assert.Equal(Value(3), _parts.Stored[0].Values[0].Value);
        Assert.Equal(Value(3), _parts.Stored[0].Reloads[0].Value);
        Assert.Same(graph, _parts.Graph);
        Assert.Same(phis, _parts.Phis);
        Assert.Equal([kept], plan.RootDependencies);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new AggregateSsaPlanAssembler(null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new AggregateSsaPlanAssembler(_parts, null!));
    }

    private static ManagedAggregateSsaDefinition Definition(int value) =>
        new(Value(value), Lane(0), ManagedAggregateSsaDefinitionKind.Store, Id(0), value);

    private sealed class Parts : IAggregateSsaEdgeCopyFinder, IAggregateSsaHeldStoreElider
    {
        public ImmutableArray<ManagedAggregateSsaEdgeCopy> Copies { get; } = [new(Id(0), Id(1), Lane(0), Value(1), Value(2))];

        public ImmutableArray<ManagedAggregateSsaMaterialization> Kept { get; } = [new(Call(9), [])];

        public AggregateSsaPhis? Phis { get; private set; }

        public AggregateSsaGraph? Graph { get; private set; }

        public ImmutableArray<ManagedAggregateSsaMaterialization> Stored { get; private set; }

        public ImmutableArray<ManagedAggregateSsaEdgeCopy> Find(AggregateSsaPhis phis)
        {
            Phis = phis;
            return Copies;
        }

        public ImmutableArray<ManagedAggregateSsaMaterialization> Elide(AggregateSsaGraph graph,
            ImmutableArray<ManagedAggregateSsaMaterialization> materializations,
            ImmutableArray<ControlFlow.Structured.StructuredBlockId> materializationBlocks,
            ImmutableArray<ManagedAggregateSsaPhi> phis)
        {
            (Graph, Stored) = (graph, materializations);
            return Kept;
        }
    }
}
