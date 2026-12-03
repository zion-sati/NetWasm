// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.Tests;

// A MethodDef's twin has the token with table byte 0x16, the method's signature and name, no body of its own in
// metadata (the compiler provides it), and is never inlined; a twin, a method the compiler provides and a runtime-async
// method have none.
public sealed class LoopTwinsTests
{
    private static readonly AssemblyIdentity Fixture = new("LoopTwins");
    private static readonly EntityKey TypeKey = new(Fixture, 0x02000002);
    private static readonly MethodDefinitionModel Method = new(new(Fixture, 0x06000123), TypeKey, "Scan", false,
        MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), 0x2050)
    {
        GenericArity = 1,
        IsVirtual = true,
        IsAggressiveInlining = true,
    };

    [Fact]
    public void AMethodDefsTwinHasTheTwinTableAndTheMethodsShape()
    {
        var twin = LoopTwins.Definition(Method);

        Assert.Equal(new EntityKey(Fixture, 0x16000123), twin.Key);
        Assert.True(LoopTwins.IsTwin(twin.Key));
        Assert.Equal(Method.Key, LoopTwins.Original(twin.Key));
        Assert.Equal((Method.Key, TypeKey, "Scan", false, Method.Signature, 1), (twin.LoopTwinOf, twin.DeclaringType, twin.Name,
            twin.IsStatic, twin.Signature, twin.GenericArity));
        Assert.Equal((false, true, false, false, true), (twin.HasBody, twin.HasManagedBody, twin.IsVirtual,
            twin.IsAggressiveInlining, twin.IsNoInlining));
        Assert.False(LoopTwins.Twins(twin));
        Assert.True(LoopTwins.Twins(Method));
    }

    [Theory]
    [InlineData(0x0A000123, false)]
    [InlineData(unchecked((int)0xC6000123), false)]
    [InlineData(0x06000123, true)]
    public void OnlyMethodDefsThatAreNotRuntimeAsyncHaveTwins(int token, bool twins)
    {
        Assert.Equal(twins, LoopTwins.Twins(Method with { Key = new(Fixture, token) }));
        Assert.False(LoopTwins.Twins(Method with { IsRuntimeAsync = true }));
        Assert.False(LoopTwins.IsTwin(new(Fixture, token)));
    }

    [Fact]
    public void ATwinInstanceGoesBackToItsMethodsInstance()
    {
        var declaring = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Fixture, "Test", "Holder`1", false),
            [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);
        var instance = new MethodInstanceModel(Method, declaring, [CliTypeIdentity.Primitive("u1", CliValueKind.I4)], Method.Signature);
        var twin = LoopTwins.Of(instance);

        Assert.Equal((declaring, instance.MethodArguments, instance.Signature), (twin.DeclaringType, twin.MethodArguments, twin.Signature));
        Assert.Equal(LoopTwins.Definition(Method), twin.Definition);
        var original = LoopTwins.Original(new Methods(Method), twin);
        Assert.Equal(instance.CanonicalName, original.CanonicalName);
        Assert.False(instance.HasEquivalentDescriptorFacts(twin));
        Assert.False(twin.HasEquivalentDescriptorFacts(twin with { Definition = twin.Definition with { LoopTwinOf = null } }));
    }

    [Fact]
    public void RejectsWhatHasNoTwin()
    {
        Assert.Throws<ArgumentNullException>(() => LoopTwins.Twins(null!));
        Assert.Throws<ArgumentNullException>(() => LoopTwins.Of(null!));
        Assert.Throws<ArgumentNullException>(() => LoopTwins.Original(null!, LoopTwins.Of(Instance())));
        Assert.Throws<ArgumentNullException>(() => LoopTwins.Original(new Methods(Method), null!));
        Assert.Throws<ArgumentException>(() => LoopTwins.Original(Method.Key));
        Assert.Throws<ArgumentException>(() => LoopTwins.Definition(LoopTwins.Definition(Method)));
        Assert.Throws<ArgumentException>(() => LoopTwins.Original(new Methods(Method), Instance()));
    }

    private static MethodInstanceModel Instance() => new(Method, CliTypeIdentity.Named(Fixture, "Test", "Holder", false), [], Method.Signature);

    private sealed class Methods(MethodDefinitionModel method) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == method.Key ? method : throw new KeyNotFoundException();
    }
}
