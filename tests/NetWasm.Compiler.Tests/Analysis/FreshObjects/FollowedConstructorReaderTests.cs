// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static ObjectReplacementFixtures;

public sealed class FollowedConstructorReaderTests
{
    private static readonly MethodInstanceModel Subject = Constructor(1, Int32);

    private static readonly ImmutableArray<ConstructorFieldStore> Stores = [new(First.Definition.Key, First.FieldType, 0, null)];

    // Every constructor leaves the stores given, or is not read.
    private sealed class Constructors(ImmutableArray<ConstructorFieldStore>? stores) : IConstructorFieldStoreReader
    {
        public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor) => stores;
    }

    private static ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor) =>
        new FollowedConstructorReader(new Constructors(Stores), new FakeFinalizers()).Read(constructor);

    private static MethodInstanceModel Of(CliTypeIdentity type) => Method(1, ".ctor", false, type);

    [Fact]
    public void WhatTheConstructorStoresIsRead()
    {
        Assert.Equal(Stores, Read(Subject));
        Assert.Equal(Stores, Read(Of(CliTypeIdentity.GenericInstantiation(Pair, [Int32]))));
        Assert.Null(new FollowedConstructorReader(new Constructors(null), new FakeFinalizers()).Read(Subject));
    }

    // Desktop .NET keeps an object with a finalizer alive up to its last read, so its reads stay.
    [Fact]
    public void AnObjectWithAFinalizerIsNotFollowed() =>
        Assert.Null(new FollowedConstructorReader(new Constructors(Stores), new FakeFinalizers(Subject.DeclaringType)).Read(Subject));

    // A string, a delegate's or an array's object is not made of fields, a struct is not one, and an open type's are not known.
    [Fact]
    public void OnlyAClosedClassIsFollowed()
    {
        Assert.Null(Read(Of(Point)));
        Assert.Null(Read(Of(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false))));
        Assert.Null(Read(Of(CliTypeIdentity.GenericInstantiation(Pair, [CliTypeIdentity.GenericParameter(false, 0)]))));
        Assert.Null(Read(Constructor(1, CliTypeIdentity.GenericParameter(false, 0))));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new FollowedConstructorReader(null!, new FakeFinalizers()));
        Assert.Throws<ArgumentNullException>(() => new FollowedConstructorReader(new Constructors(null), null!));
        Assert.Throws<ArgumentNullException>(() => Read(null!));
    }
}
