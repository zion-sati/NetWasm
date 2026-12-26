// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.InterfaceMembers.InterfaceMemberFixtures;

namespace NetWasm.Compiler.Tests.Analysis.InterfaceMembers;

public sealed class StaticInterfaceMethodResolverTests
{
    private static readonly CliTypeIdentity Type = Named("Type");
    private static readonly CliTypeIdentity BaseType = Named("Base");
    private static readonly MethodInstanceModel Called = Method(20, Named("Contract"));
    private static readonly MethodInstanceModel Variant = Method(20, Named("Variant"));
    private static readonly MethodInstanceModel Default = Method(33, Named("Contract"));

    private static MethodInstanceModel? Resolve(
        MethodInstanceModel? defaultBody, params (CliTypeIdentity Type, MethodInstanceModel Declaration, MethodInstanceModel Body)[] bodies) =>
        new StaticInterfaceMethodResolver(new Bodies(bodies), new Defaults(defaultBody), new Declarations(), new Bases((Type, BaseType)))
            .Resolve(Type, Called);

    [Fact]
    public void TheTypesImplementationOfTheInterfaceCalledComesFirst()
    {
        var body = Method(30, Type);

        Assert.Same(body, Resolve(Default, (BaseType, Called, Method(31, BaseType)), (Type, Variant, Method(32, Type)), (Type, Called, body)));
    }

    // Desktop .NET decides type by type: the type's variant implementation comes before its base type's exact one.
    [Fact]
    public void TheTypesVariantImplementationComesBeforeItsBasesExactOne()
    {
        var body = Method(30, Type);

        Assert.Same(body, Resolve(Default, (BaseType, Called, Method(31, BaseType)), (Type, Variant, body)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABasesImplementationComesBeforeADefaultOne(bool variant)
    {
        var body = Method(30, BaseType);

        Assert.Same(body, Resolve(Default, (BaseType, variant ? Variant : Called, body)));
    }

    [Fact]
    public void ADefaultImplementationRunsWhereNoTypeHasOne() => Assert.Same(Default, Resolve(Default));

    [Fact]
    public void ATypeWithoutAnImplementationHasNone() => Assert.Null(Resolve(null));

    [Fact]
    public void RejectsMissingCollaboratorsAndArguments()
    {
        var (bodies, defaults, declarations, bases) = (new Bodies(), new Defaults(null), new Declarations(), new Bases());
        var resolver = new StaticInterfaceMethodResolver(bodies, defaults, declarations, bases);

        Assert.Throws<ArgumentNullException>(() => new StaticInterfaceMethodResolver(null!, defaults, declarations, bases));
        Assert.Throws<ArgumentNullException>(() => new StaticInterfaceMethodResolver(bodies, null!, declarations, bases));
        Assert.Throws<ArgumentNullException>(() => new StaticInterfaceMethodResolver(bodies, defaults, null!, bases));
        Assert.Throws<ArgumentNullException>(() => new StaticInterfaceMethodResolver(bodies, defaults, declarations, null!));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!, Called));
        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(Type, null!));
    }

    private sealed class Declarations : IVariantDeclarationReader
    {
        public IEnumerable<MethodInstanceModel> Read(CliTypeIdentity type, MethodInstanceModel declaration) => [declaration, Variant];
    }

    private sealed class Bodies(params (CliTypeIdentity Type, MethodInstanceModel Declaration, MethodInstanceModel Body)[] bodies)
        : IExplicitImplementationFinder
    {
        public MethodInstanceModel? Find(CliTypeIdentity type, MethodInstanceModel declaration, bool variant)
        {
            Assert.False(variant);
            return bodies.FirstOrDefault(entry => entry.Type.Equals(type) && entry.Declaration == declaration).Body;
        }
    }

    private sealed class Defaults(MethodInstanceModel? body) : IDefaultImplementationFinder
    {
        public MethodInstanceModel? Find(CliTypeIdentity type, MethodInstanceModel declaration)
        {
            Assert.Equal((Type, Called), (type, declaration));
            return body;
        }
    }
}
