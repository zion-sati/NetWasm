// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

public sealed class BooleanOperatorResolverTests
{
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Tri = CliTypeIdentity.Named(DeclaredTypeFixture.Assembly, "Fixture", "Tri", false);
    private static readonly CliTypeIdentity Nullable = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(DeclaredTypeFixture.Assembly, "System", "Nullable`1", true), [Tri]);

    [Fact]
    public void TheOperatorOnTheTypeItselfIsFound()
    {
        var type = new DeclaredTypeFixture("Fixture", "Tri",
            ("op_True", true, On(Nullable)), ("op_True", true, On(Tri)), ("op_False", true, On(Tri)), ("op_False", false, On(Tri)));

        Assert.Equal(type.Instance(1).Definition, Resolver(type).Resolve(Tri, isTrue: true)!.Definition);
        Assert.Equal(type.Instance(2).Definition, Resolver(type).Resolve(Tri, isTrue: false)!.Definition);
        Assert.Empty(type.Context!.Value.TypeArguments);
    }

    [Fact]
    public void AGenericTypesOperatorHasItsArguments()
    {
        var generic = CliTypeIdentity.GenericInstantiation(Tri, [Bool]);
        var type = new DeclaredTypeFixture("Fixture", "Tri", ("op_True", true, On(generic)));

        Assert.NotNull(Resolver(type).Resolve(generic, isTrue: true));
        Assert.Equal([Bool], type.Context!.Value.TypeArguments.AsEnumerable());
    }

    [Fact]
    public void ATypeWithoutOneHasNone()
    {
        Assert.Null(Resolver(new("Fixture", "Tri", ("op_False", true, On(Tri)))).Resolve(Tri, isTrue: true));
        Assert.Null(Resolver(new("Fixture", "Tri", ("op_True", true, On(Nullable)))).Resolve(Tri, isTrue: true));
        Assert.Null(Resolver(new("Fixture", "Tri", ("op_True", true, new(Bool, [])))).Resolve(Tri, isTrue: true));
    }

    [Fact]
    public void ItNeedsItsCollaborators()
    {
        var type = new DeclaredTypeFixture("Fixture", "Tri");
        Assert.Throws<ArgumentNullException>("typeDefinitions", () => new BooleanOperatorResolver(null!, type, type, type));
        Assert.Throws<ArgumentNullException>("methods", () => new BooleanOperatorResolver(type, null!, type, type));
        Assert.Throws<ArgumentNullException>("methodInstances", () => new BooleanOperatorResolver(type, type, null!, type));
        Assert.Throws<ArgumentNullException>("symbols", () => new BooleanOperatorResolver(type, type, type, null!));
        Assert.Throws<ArgumentNullException>("type", () => Resolver(type).Resolve(null!, isTrue: true));
    }

    private static MethodSignatureModel On(CliTypeIdentity type) => new(Bool, [type]);

    private static BooleanOperatorResolver Resolver(DeclaredTypeFixture type) => new(type, type, type, type);
}
