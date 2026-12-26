// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class StackTraceMethodIdProviderTests
{
    [Fact]
    public void ProviderResolvesDirectAndConstructedMethodsOrZero()
    {
        var provider = As<IStackTraceMethodIdProvider>(new StackTraceMethodIdProvider());
        var program = new FakeProgram();
        var method = program.GetMethod(ConstructorKey);
        var instance = new MethodInstanceModel(
            method,
            CliTypeIdentity.GenericInstantiation(
                CliTypeIdentity.Named(
                    Assembly,
                    "Test",
                    "Generic`1",
                    isValueType: false),
                [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]),
            [],
            method.Signature);
        var plan = new StackTraceMethodPlan(
            ImmutableDictionary<EntityKey, int>.Empty.Add(method.Key, 7),
            ImmutableDictionary<string, int>.Empty.Add(instance.CanonicalName, 11),
            [],
            ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty,
            4,
            5);

        Assert.Equal(7, provider.GetId(StackTraceMethodLookups.Of(plan), method, null).Number.Value);
        Assert.Equal(11, provider.GetId(StackTraceMethodLookups.Of(plan), method, instance).Number.Value);
        Assert.Equal(0, provider.GetId(
            StackTraceMethodLookups.Of(plan with { DirectMethodIds = ImmutableDictionary<EntityKey, int>.Empty }),
            method,
            null).Number.Value);
        Assert.Equal(0, provider.GetId(
            StackTraceMethodLookups.Of(plan with { ConstructedMethodIds = ImmutableDictionary<string, int>.Empty }),
            method,
            instance).Number.Value);
    }

    // A loop twin takes its method's id, direct or constructed: it records its locations in the method's frame.
    [Fact]
    public void ALoopTwinTakesItsMethodsId()
    {
        var provider = As<IStackTraceMethodIdProvider>(new StackTraceMethodIdProvider());
        var template = new FakeProgram().GetMethod(ConstructorKey);
        var method = template with { Key = new EntityKey(Assembly, 0x06000401) };
        var instance = new MethodInstanceModel(method, CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "Test", "Generic`1", isValueType: false), [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]),
            [], method.Signature);
        var plan = new StackTraceMethodPlan(
            ImmutableDictionary<EntityKey, int>.Empty.Add(method.Key, 7),
            ImmutableDictionary<string, int>.Empty.Add(instance.CanonicalName, 11),
            [],
            ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty,
            4,
            5);
        var twin = LoopTwins.Of(instance);

        Assert.Equal(7, provider.GetId(StackTraceMethodLookups.Of(plan), twin.Definition, null).Number.Value);
        Assert.Equal(11, provider.GetId(StackTraceMethodLookups.Of(plan), twin.Definition, twin).Number.Value);
    }

    // A known-argument copy takes its method's id, direct or constructed, and a loop twin of a copy too: a copy's frames
    // are its method's.
    [Fact]
    public void ACopyTakesItsMethodsId()
    {
        var provider = As<IStackTraceMethodIdProvider>(new StackTraceMethodIdProvider());
        var method = new FakeProgram().GetMethod(ConstructorKey);
        var direct = new MethodInstanceModel(method, CliTypeIdentity.Named(Assembly, "Test", "Plain", isValueType: false), [],
            method.Signature);
        var generic = new MethodInstanceModel(method, CliTypeIdentity.GenericInstantiation(
            CliTypeIdentity.Named(Assembly, "Test", "Generic`1", isValueType: false), [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]),
            [], method.Signature);
        var plan = new StackTraceMethodPlan(
            ImmutableDictionary<EntityKey, int>.Empty.Add(method.Key, 7),
            ImmutableDictionary<string, int>.Empty.Add(generic.CanonicalName, 11),
            [],
            ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty,
            4,
            5);
        var known = KnownArgumentSet.Of([new(0, KnownNull.Instance)]);

        Assert.Equal(7, provider.GetId(StackTraceMethodLookups.Of(plan), method, direct with { KnownArguments = known }).Number.Value);
        Assert.Equal(11, provider.GetId(StackTraceMethodLookups.Of(plan), method, generic with { KnownArguments = known }).Number.Value);
        var twin = LoopTwins.Of(generic with { KnownArguments = known });
        Assert.Equal(11, provider.GetId(StackTraceMethodLookups.Of(plan), twin.Definition, twin).Number.Value);
    }

    [Fact]
    public void ProviderRejectsMissingRequiredInputs()
    {
        var provider = As<IStackTraceMethodIdProvider>(new StackTraceMethodIdProvider());
        var method = new FakeProgram().GetMethod(ConstructorKey);

        Assert.Throws<ArgumentNullException>(() => provider.GetId(null!, method, null));
        Assert.Throws<ArgumentNullException>(() => provider.GetId(
            StackTraceMethodLookups.None,
            null!,
            null));
    }

    private static T As<T>(T value) => value;
}
