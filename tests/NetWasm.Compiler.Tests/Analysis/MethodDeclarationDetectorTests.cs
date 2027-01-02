// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A feature's methods are declared when a type of one of the names has a method of one of the names; the type alone, or a
// method of the name on another type, declares none.
public sealed class MethodDeclarationDetectorTests
{
    private static readonly AssemblyIdentity Library = new("Library");
    private static readonly ImmutableHashSet<string> Owners = ["System.Type", "System.Attribute"];
    private static readonly ImmutableHashSet<string> Names = ["GetMethod", "GetField"];

    [Theory]
    [InlineData("Type", "GetField", true)]
    [InlineData("Attribute", "GetMethod", true)]
    [InlineData("Type", "get_Name", false)]
    [InlineData("Other", "GetField", false)]
    public void AMethodCountsOnItsOwnerOnly(string type, string method, bool declared) =>
        Assert.Equal(declared, Detect([Type(type, 1, 7)], new Methods((7, method))));

    [Fact]
    public void TheLaterMethodAndTypeCount() =>
        Assert.True(Detect([Type("Attribute", 1), Type("Type", 2, 7, 8)], new Methods((7, "get_Name"), (8, "GetMethod"))));

    [Fact]
    public void AProgramWithoutTypesDeclaresNone() => Assert.False(Detect([], new Methods()));

    [Fact]
    public void MissingArgumentsAreRejected()
    {
        var detector = new MethodDeclarationDetector(new Methods());
        Assert.Throws<ArgumentNullException>("methods", () => new MethodDeclarationDetector(null!));
        Assert.Throws<ArgumentNullException>("owners", () => detector.Detect([], null!, Names));
        Assert.Throws<ArgumentNullException>("names", () => detector.Detect([], Owners, null!));
    }

    private static bool Detect(ImmutableArray<TypeDefinitionModel> types, Methods methods) =>
        ((IMethodDeclarationDetector)new MethodDeclarationDetector(methods)).Detect(types, Owners, Names);

    private static TypeDefinitionModel Type(string name, int token, params int[] methods) =>
        new(new(Library, token), "System", name, false, [], [.. methods.Select(method => new EntityKey(Library, method))]);

    private sealed class Methods(params (int Token, string Name)[] methods) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, new(Library, 1),
            methods.Single(method => method.Token == key.MetadataToken).Name, false,
            MethodSignatureModel.Create(CliValueKind.Void), 0);
    }
}
