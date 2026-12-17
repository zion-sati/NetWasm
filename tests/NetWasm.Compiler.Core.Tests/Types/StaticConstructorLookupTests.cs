// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.Tests.Types;

// Static calls and static field accesses ask for their owner's type initializer at every site, so a type scans its
// methods once per method list: asking again on a type with thousands of methods must not scan them again.
public sealed class StaticConstructorLookupTests
{
    private static readonly AssemblyIdentity Assembly = new("Initializers");
    private static readonly EntityKey Type = new(Assembly, 0x02000001);

    [Fact]
    public void ATypeScansItsMethodsOncePerMethodList()
    {
        var methods = new Methods(Named(0x06000001, "Read"), Named(0x06000002, ".cctor"), Named(0x06000003, "Write"));
        var type = Owner(methods.Keys);

        Assert.Equal(new EntityKey(Assembly, 0x06000002), type.FindStaticConstructor(methods));
        Assert.Equal(3, methods.Reads);
        for (var i = 0; i < 1000; i++)
        {
            Assert.Equal(new EntityKey(Assembly, 0x06000002), type.FindStaticConstructor(methods));
        }
        Assert.Equal(3, methods.Reads);
    }

    [Fact]
    public void ACopyWithOtherMethodsLooksAgain()
    {
        var methods = new Methods(Named(0x06000001, "Read"), Named(0x06000002, ".cctor"));
        var type = Owner(methods.Keys);
        Assert.NotNull(type.FindStaticConstructor(methods));

        var withoutInitializer = type with { Methods = [new EntityKey(Assembly, 0x06000001)] };

        Assert.Null(withoutInitializer.FindStaticConstructor(methods));
        Assert.NotNull(type.FindStaticConstructor(methods));
        // The cached answer takes no part in equality.
        Assert.Equal(Owner(methods.Keys), type);
    }

    [Fact]
    public void ATypeWithoutAnInitializerHasNone()
    {
        var methods = new Methods(Named(0x06000001, "Read"), Named(0x06000003, ".ctor"));

        Assert.Null(Owner(methods.Keys).FindStaticConstructor(methods));
        Assert.Null(Owner([]).FindStaticConstructor(methods));
    }

    [Fact]
    public void TwoInitializersAreInvalidMetadata()
    {
        var methods = new Methods(Named(0x06000001, ".cctor"), Named(0x06000002, ".cctor"));

        var exception = Assert.Throws<InvalidOperationException>(() => Owner(methods.Keys).FindStaticConstructor(methods));
        Assert.Contains(Type.ToString(), exception.Message, StringComparison.Ordinal);
    }

    private static TypeDefinitionModel Owner(ImmutableArray<EntityKey> methods) =>
        new(Type, "Tests", "Owner", false, [], methods);

    private static MethodDefinitionModel Named(int token, string name) =>
        new(new EntityKey(Assembly, token), Type, name, name == ".cctor", MethodSignatureModel.Create(CliValueKind.Void), 0);

    private sealed class Methods(params MethodDefinitionModel[] methods) : IMethodRepository
    {
        public int Reads { get; private set; }

        public ImmutableArray<EntityKey> Keys { get; } = [.. methods.Select(method => method.Key)];

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            Reads++;
            return methods.Single(method => method.Key == key);
        }
    }
}
