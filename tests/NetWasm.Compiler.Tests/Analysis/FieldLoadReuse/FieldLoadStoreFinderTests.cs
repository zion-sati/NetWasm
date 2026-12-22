// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadStoreFinderTests
{
    private readonly Owners _owners = new();

    private Dictionary<int, FieldLoadKey> Find(CilBuilder code, FieldLoadScan? scan = null) =>
        new FieldLoadStoreFinder(Fields, new Containers(), _owners).Find(Body(code), scan ?? Scan());

    private static FieldLoadScan Scan(int[]? filter = null, Slot[]? exposed = null, EntityKey[]? addressed = null) =>
        new([0], [.. filter ?? []], new HashSet<Slot>(exposed ?? []), [.. addressed ?? []]);

    [Fact]
    public void ASlotsFieldStoreAndAStaticStoreAreStores()
    {
        _owners.Of[0] = First;

        var stores = Find(new CilBuilder().Op(CilOperation.StoreField, On(X)).Op(CilOperation.StoreStaticField, On(S))
            .Op(CilOperation.StoreField, On(Y)).Return());

        // The store of Y has no slot the owner finder knows.
        Assert.Equal([0, 1], stores.Keys.Order().ToArray());
        Assert.Equal(Key(First, X), stores[0]);
        Assert.Equal(Key(null, S), stores[1]);
        Assert.Equal([0], _owners.Starts!.ToArray());
    }

    [Theory]
    [InlineData(CilOperation.Volatile)]
    [InlineData(CilOperation.Unaligned)]
    public void APrefixedStoreIsNone(CilOperation prefix) =>
        Assert.Empty(Find(new CilBuilder().Op(prefix).Op(CilOperation.StoreStaticField, On(S)).Return()));

    [Fact]
    public void WhatTheScanRulesOutIsNone()
    {
        _owners.Of[0] = First;
        var code = new CilBuilder().Op(CilOperation.StoreField, On(X)).Return();

        Assert.Empty(Find(code, Scan(filter: [0])));
        Assert.Empty(Find(code, Scan(exposed: [First])));
        Assert.Empty(Find(code, Scan(addressed: [X.Key])));
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.StoreStaticField, new CilOperand.Index(0)).Return()));
        Assert.Single(Find(code, Scan(exposed: [Second])));
    }

    [Theory]
    [InlineData("i4", true)]
    [InlineData("u4", true)]
    [InlineData("u1", false)]
    [InlineData("enum", false)]
    [InlineData("i8", true)]
    [InlineData("native", true)]
    [InlineData("reference", true)]
    [InlineData("by reference", false)]
    [InlineData("single", false)]
    public void AStoreIsOneOnlyWhereTheFieldHoldsTheStoredValueUnchanged(string type, bool holds)
    {
        var identity = type switch
        {
            "i4" => Integer,
            "u4" => CliTypeIdentity.Primitive("u4", CliValueKind.I4),
            "u1" => CliTypeIdentity.Primitive("u1", CliValueKind.I4),
            "enum" => CliTypeIdentity.Named(Assembly, "Fixtures", "Color", true, CliValueKind.I4),
            "i8" => CliTypeIdentity.Primitive("i8", CliValueKind.I8),
            "native" => CliTypeIdentity.Primitive("intptr", CliValueKind.NativeInt),
            "reference" => AnyReference,
            "by reference" => CliTypeIdentity.ManagedByReference(Integer),
            _ => CliTypeIdentity.Primitive("r4", CliValueKind.F4),
        };
        var field = new FieldInstanceModel(S, AnyReference, identity);

        var stores = Find(new CilBuilder().Op(CilOperation.StoreStaticField, new CilOperand.FieldInstance(field)).Return());

        Assert.Equal(holds, stores.Count == 1);
    }

    [Theory]
    [InlineData("fields")]
    [InlineData("containers")]
    [InlineData("storeOwners")]
    public void CollaboratorsAreRequired(string missing) => Assert.Equal(missing, Assert.Throws<ArgumentNullException>(
        () => new FieldLoadStoreFinder(
            missing == "fields" ? null! : Fields,
            missing == "containers" ? null! : new Containers(),
            missing == "storeOwners" ? null! : _owners)).ParamName);

    private sealed class Containers : IFieldContainers
    {
        public FieldContainer Of(CilMethodBody body, Slot owner, CilOperand operand) => FieldContainer.Object;
    }

    private sealed class Owners : IFieldStoreOwnerFinder
    {
        public Dictionary<int, Slot> Of { get; } = [];
        public HashSet<int>? Starts { get; private set; }

        public IReadOnlyDictionary<int, Slot> Find(ImmutableArray<CilInstruction> instructions, HashSet<int> blockStarts)
        {
            Starts = blockStarts;
            return Of;
        }
    }
}
