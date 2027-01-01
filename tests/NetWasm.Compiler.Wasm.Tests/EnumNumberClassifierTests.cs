// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class EnumNumberClassifierTests
{
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly AssemblyIdentity App = new("App");

    // Those whose TypeCode is from Boolean to Double, and enums of them. A native integer's TypeCode is any object's.
    [Theory]
    [InlineData("Boolean", true)]
    [InlineData("Char", true)]
    [InlineData("SByte", true)]
    [InlineData("Byte", true)]
    [InlineData("Int16", true)]
    [InlineData("UInt16", true)]
    [InlineData("Int32", true)]
    [InlineData("UInt32", true)]
    [InlineData("Int64", true)]
    [InlineData("UInt64", true)]
    [InlineData("IntPtr", false)]
    [InlineData("UIntPtr", false)]
    [InlineData("Single", true)]
    [InlineData("Double", true)]
    [InlineData("Decimal", false)]
    public void ANumberAndAnEnumOfItAnswerAlike(string name, bool expected)
    {
        var (number, kind) = (Type(CoreLib, "System", name), Type(App, "", "Kind"));
        var numbers = new EnumNumberClassifier(new Definitions(
            (number, Definition(CoreLib, "System", name)), (kind, Definition(App, "", "Kind") with { IsEnum = true, EnumUnderlyingType = number })));

        Assert.Equal((expected, expected), (numbers.IsEnumNumber(number), numbers.IsEnumNumber(kind)));
    }

    [Fact]
    public void EachArgumentHasToBeGiven()
    {
        Assert.Throws<ArgumentNullException>("definitions", () => new EnumNumberClassifier(null!));
        Assert.Throws<ArgumentNullException>("type", () => new EnumNumberClassifier(new Definitions()).IsEnumNumber(null!));
    }

    private static CliTypeIdentity Type(AssemblyIdentity assembly, string home, string name) => CliTypeIdentity.Named(assembly, home, name, isValueType: true);

    private static TypeDefinitionModel Definition(AssemblyIdentity assembly, string home, string name) => new(new(assembly, 0x02000002), home, name, true, [], []);

    private sealed class Definitions(params (CliTypeIdentity Type, TypeDefinitionModel Definition)[] known) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity type) => known.Single(one => one.Type.Equals(type)).Definition;
    }
}
