// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class KeptUnitsTests
{
    // An edit the cutoff refuses early never reads the store, so ending it reads nothing either.
    [Fact]
    public void AStoreNobodyAskedForIsNeverRead()
    {
        var store = new Lazy<UnitStore>(() => throw new InvalidOperationException("The unit store was read."));

        new KeptUnits(store, new(() => throw new InvalidOperationException("The answers were read."))).Dispose();

        Assert.False(store.IsValueCreated);
    }

    [Fact]
    public void AStoreThatWasReadIsReadOnce()
    {
        var store = UnitStore.Empty;
        var units = new KeptUnits(new(() => store), new(() => UnitAnswers.Over(store, ValidationTestData.Methods(), ValidationTestData.Fields())));

        Assert.Same(store, units.Store);
        Assert.Same(units.Answers, units.Answers);

        units.Dispose();
    }
}
