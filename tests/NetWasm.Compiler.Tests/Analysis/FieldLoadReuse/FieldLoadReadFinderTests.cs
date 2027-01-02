// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.FieldLoadReuse.FieldReuseFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FieldLoadReuse;

public sealed class FieldLoadReadFinderTests
{
    private readonly Containers _containers = new();

    private Dictionary<int, FieldLoadRead> Find(CilBuilder code, FieldLoadScan? scan = null) =>
        new FieldLoadReadFinder(Fields, Keys(_containers)).Find(Body(code), scan ?? Scan());

    private static FieldLoadScan Scan(int[]? starts = null, int[]? filter = null, Slot[]? exposed = null,
        EntityKey[]? addressed = null) =>
        new([.. starts ?? [0]], [.. filter ?? []], new HashSet<Slot>(exposed ?? []), [.. addressed ?? []]);

    [Fact]
    public void ASlotsFieldAndAStaticAreReads()
    {
        var reads = Find(new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, On(X))
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadField, On(Y)).Op(CilOperation.LoadStaticField, On(S)).Return());

        Assert.Equal([1, 3, 4], reads.Keys.Order().ToArray());
        Assert.Equal(Key(First, X, FieldContainer.Object), reads[1].Key);
        Assert.Equal(Key((true, 0), Y), reads[3].Key);
        Assert.Equal(Key(null, S), reads[4].Key);
        Assert.Equal(CliValueKind.I4, reads[4].Type.StackKind);
        Assert.Equal([First, (true, 0)], _containers.Asked);
    }

    [Fact]
    public void AReadWithNoSlotInItsBlockOrWithAPrefixIsNone()
    {
        // At offset 0, after no slot load, at a block start and behind a volatile prefix.
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.LoadField, On(X)).Return()));
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.Duplicate).Op(CilOperation.LoadField, On(X)).Return()));
        Assert.Empty(Find(new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, On(X)).Return(),
            Scan(starts: [0, 1])));
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.Volatile).Op(CilOperation.LoadStaticField, On(S)).Return()));
        Assert.Single(Find(new CilBuilder().Op(CilOperation.LoadStaticField, On(S)).Return()));
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.LoadStaticField, new CilOperand.Index(0)).Return()));
    }

    [Fact]
    public void WhatTheScanRulesOutIsNone()
    {
        var code = new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadField, On(X)).Return();

        Assert.Empty(Find(code, Scan(filter: [1])));
        Assert.Empty(Find(code, Scan(exposed: [First])));
        Assert.Empty(Find(code, Scan(addressed: [X.Key])));
        Assert.Single(Find(code, Scan(exposed: [Second], addressed: [Y.Key])));
    }

    [Fact]
    public void AStructFieldIsNone()
    {
        var value = CliTypeIdentity.Named(Assembly, "Fixtures", "Value", true);
        var field = new FieldInstanceModel(X, AnyReference, value);

        Assert.Empty(Find(new CilBuilder().Local(CilOperation.LoadLocal, 0)
            .Op(CilOperation.LoadField, new CilOperand.FieldInstance(field)).Return()));
    }

    [Theory]
    [InlineData("fields")]
    [InlineData("keys")]
    public void CollaboratorsAreRequired(string missing) => Assert.Equal(missing, Assert.Throws<ArgumentNullException>(
        () => new FieldLoadReadFinder(missing == "fields" ? null! : Fields, missing == "keys" ? null! : Keys(_containers))).ParamName);

    private sealed class Containers : IFieldContainers
    {
        public List<Slot> Asked { get; } = [];

        public FieldContainer Of(CilMethodBody body, Slot owner, CilOperand operand)
        {
            Asked.Add(owner);
            return FieldContainer.Object;
        }
    }
}
