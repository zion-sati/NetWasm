// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class ReducedArrayElementResolverTests
{
    private static readonly AssemblyIdentity Assembly = new("Tests");

    [Theory]
    [InlineData("i1", "i1/u1")]
    [InlineData("u1", "i1/u1")]
    [InlineData("i2", "i2/u2")]
    [InlineData("u2", "i2/u2")]
    [InlineData("i4", "i4/u4")]
    [InlineData("u4", "i4/u4")]
    [InlineData("i8", "i8/u8")]
    [InlineData("u8", "i8/u8")]
    [InlineData("nativeint", "nativeint/nativeuint")]
    [InlineData("nativeuint", "nativeint/nativeuint")]
    [InlineData("bool", null)]
    [InlineData("char", null)]
    [InlineData("f4", null)]
    public void SignedAndUnsignedElementsOfAWidthReduceToOneType(string primitive, string? reduced) =>
        Assert.Equal(reduced, Resolver().Resolve(CliTypeIdentity.Primitive(primitive, CliValueKind.I4)));

    // An enum decoded from another assembly's reference carries no underlying type; its definition has it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEnumReducesThroughItsUnderlyingType(bool known)
    {
        var type = CliTypeIdentity.Named(Assembly, "Tests", "Number", isValueType: true);
        var stored = CliTypeIdentity.Primitive("u2", CliValueKind.I4);

        Assert.Equal("i2/u2", Resolver(stored).Resolve(known ? type.WithStackStorageType(stored) : type));
    }

    [Fact]
    public void AnotherValueTypeReducesToNothing() =>
        Assert.Null(Resolver().Resolve(CliTypeIdentity.Named(Assembly, "Tests", "Pair", isValueType: true)));

    [Fact]
    public void RequiresTheDefinitions() => Assert.Throws<ArgumentNullException>(() => new ReducedArrayElementResolver(null!));

    private static ReducedArrayElementResolver Resolver(CliTypeIdentity? underlying = null) => new(new Definitions(underlying));

    private sealed class Definitions(CliTypeIdentity? underlying) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type)
        {
            var definition = new TypeDefinitionModel(new EntityKey(Assembly, 1), "Tests", "Type", true, [], []);
            return underlying is null ? definition : definition with { IsEnum = true, EnumUnderlyingType = underlying };
        }
    }
}
