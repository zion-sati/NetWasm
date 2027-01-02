// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class IntrinsicTypeRootApplierTests
{
    private readonly ExpansionSession _closure = new();

    private void Apply(RuntimeIntrinsicTypeRootPlan plan) =>
        new IntrinsicTypeRootApplier(_closure.World, _closure.World).Apply(_closure.Session, plan);

    [Fact]
    public void AddsEveryKindOfRootThePlanNames()
    {
        var made = _closure.World.Define("Test.Made");
        var initialized = _closure.World.Define("Test.Initialized", 0, ".cctor");
        var raw = _closure.World.Define("Test.Raw").Identity;
        var callback = _closure.World.Define("Test.Callback").Identity;
        var marshalled = _closure.World.Define("Test.Marshalled", 0, ".ctor").Identity;
        var allocated = _closure.World.Define("Test.Allocated").Identity;
        _closure.World.Delegates.Add(callback);

        Apply(new([made.Identity], [allocated])
        {
            InitializedTypes = [initialized.Identity],
            UninitializedObjectTypes = [raw, callback],
            StructMarshallingTypes = [marshalled],
            StructMarshallingFieldNames = true,
            StructMarshallingConstructors = true,
        });

        Assert.Equal([made.Identity, raw], _closure.Ledger.RuntimeTypes);
        Assert.Equal([made.Identity, raw], _closure.Ledger.TypeObjects);
        Assert.Single(_closure.Ledger.StaticInitializers);
        Assert.Equal([raw], _closure.Ledger.UninitializedObjectTypes);
        Assert.Equal([raw, allocated], _closure.Ledger.AllocatedTypes);
        Assert.Equal([marshalled], _closure.Ledger.StructMarshallingTypes);
        Assert.True(_closure.Ledger.StructMarshallingFieldNames);
        Assert.Equal(marshalled, Assert.Single(_closure.Ledger.StructMarshallingConstructors).Key);
    }

    [Fact]
    public void AddsNoStructureConstructorUnlessThePlanAsksForThem()
    {
        var marshalled = _closure.World.Define("Test.Marshalled", 0, ".ctor").Identity;

        Apply(new([], []) { StructMarshallingTypes = [marshalled] });

        Assert.Empty(_closure.Ledger.StructMarshallingConstructors);
        Assert.False(_closure.Ledger.StructMarshallingFieldNames);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new IntrinsicTypeRootApplier(null!, _closure.World));
        Assert.Throws<ArgumentNullException>(() => new IntrinsicTypeRootApplier(_closure.World, null!));
    }
}
