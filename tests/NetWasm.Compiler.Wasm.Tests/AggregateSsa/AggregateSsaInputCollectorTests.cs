// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Xunit;
using static NetWasm.Compiler.Wasm.Tests.AggregateSsa.SsaFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AggregateSsa;

public sealed class AggregateSsaInputCollectorTests
{
    [Fact]
    public void CollectsTheLanesAndWhatTouchesThemForTheSelectedStorages()
    {
        var unselected = new ManagedAggregateStorageId(ManagedAggregateStorageKind.Local, 7);
        var analysis = Analysis([Storage(Pair), Storage(Other, 4), Storage(unselected)],
            [Access(0, 0, writes: true), Access(1, 0, writes: false, storage: unselected)],
            [Call(2, reload: true), Call(2, reload: true, storage: Other), Call(3), Call(4, storage: unselected)]);
        var selected = analysis.Storages.Remove(unselected);

        var inputs = new AggregateSsaInputCollector().Collect(analysis, selected);

        Assert.Equal([Lane(0, Other), Lane(0), Lane(4)], inputs.Lanes);
        Assert.Equal([Lane(0), Lane(4)], inputs.LanesByStorage[Pair]);
        Assert.Equal([0], inputs.Accesses.Keys);
        Assert.Equal([2, 3], inputs.Materializations.Keys.Order());
        Assert.Equal(2, inputs.Materializations[2].Length);
        Assert.Equal([2], inputs.ReloadLanes.Keys);
        Assert.Equal([Lane(0, Other), Lane(0), Lane(4)], inputs.ReloadLanes[2]);
    }
}
