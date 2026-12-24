// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class ReadOnlySpanElementsTests
{
    [Theory]
    [InlineData("bool", CliValueKind.I4, 1)]
    [InlineData("i1", CliValueKind.I4, 1)]
    [InlineData("u1", CliValueKind.I4, 1)]
    [InlineData("char", CliValueKind.I4, 2)]
    [InlineData("i2", CliValueKind.I4, 2)]
    [InlineData("u2", CliValueKind.I4, 2)]
    [InlineData("i4", CliValueKind.I4, 4)]
    [InlineData("u4", CliValueKind.I4, 4)]
    [InlineData("f4", CliValueKind.F4, 4)]
    [InlineData("i8", CliValueKind.I8, 8)]
    [InlineData("u8", CliValueKind.I8, 8)]
    [InlineData("f8", CliValueKind.F8, 8)]
    public void EverySupportedPrimitiveHasItsWidth(string canonicalName, CliValueKind stackKind, int width)
    {
        var primitive = CliTypeIdentity.Primitive(canonicalName, stackKind);

        Assert.True(ReadOnlySpanElements.TryGetPrimitiveSize(primitive, out var size));
        Assert.Equal(width, size);
        Assert.True(ReadOnlySpanElements.TryGetElementSize(primitive, CreateSpanFixture.Definitions, out var elementSize));
        Assert.Equal(width, elementSize);
    }

    [Fact]
    public void ANativeIntegerHasNoFixedWidth()
    {
        var native = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);

        Assert.False(ReadOnlySpanElements.TryGetPrimitiveSize(native, out _));
        Assert.False(ReadOnlySpanElements.TryGetElementSize(native, CreateSpanFixture.Definitions, out _));
    }

    // Roslyn reads a constant span of an enum from data as its underlying type's (RuntimeHelpers.CreateSpan<TEnum>).
    [Theory]
    [InlineData("u1", CliValueKind.I4, 1)]
    [InlineData("i2", CliValueKind.I4, 2)]
    [InlineData("u4", CliValueKind.I4, 4)]
    [InlineData("i8", CliValueKind.I8, 8)]
    public void AnEnumTakesItsUnderlyingPrimitivesWidth(string underlying, CliValueKind stackKind, int width)
    {
        var element = CliTypeIdentity.Named(new AssemblyIdentity("App"), "App", "Color", isValueType: true, stackKind)
            .WithStackStorageType(CliTypeIdentity.Primitive(underlying, stackKind));

        Assert.True(ReadOnlySpanElements.TryGetElementSize(element, CreateSpanFixture.Definitions, out var size));
        Assert.Equal(width, size);
    }

    // An enum from another assembly is a type argument decoded from a reference, with no underlying type of its own:
    // its definition's gives the width.
    [Fact]
    public void AReferencedEnumTakesItsDefinitionsUnderlyingWidth()
    {
        var element = CliTypeIdentity.Named(new AssemblyIdentity("App"), "App", "Referenced", isValueType: true);

        Assert.True(ReadOnlySpanElements.TryGetElementSize(element, CreateSpanFixture.Definitions, out var size));
        Assert.Equal(2, size);
    }

    [Fact]
    public void AStructWithoutAPrimitiveStorageHasNoWidth()
    {
        var element = CliTypeIdentity.Named(new AssemblyIdentity("App"), "App", "Pair", isValueType: true);

        Assert.False(ReadOnlySpanElements.TryGetElementSize(element, CreateSpanFixture.Definitions, out _));
    }

    [Fact]
    public void ReadsTheElementOfAReadOnlySpanInstantiationAndNothingElse()
    {
        var fixture = new CreateSpanFixture();

        Assert.True(ReadOnlySpanElements.TryGetReadOnlySpanElement(fixture.Span, out var element));
        Assert.Equal(fixture.Element, element);
        Assert.False(ReadOnlySpanElements.TryGetReadOnlySpanElement(fixture.Element, out _));
        Assert.False(ReadOnlySpanElements.TryGetReadOnlySpanElement(
            new CreateSpanFixture(CreateSpanFault.ReturnName).Span, out _));
        Assert.False(ReadOnlySpanElements.TryGetReadOnlySpanElement(
            new CreateSpanFixture(CreateSpanFault.ReturnArguments).Span, out _));
        Assert.False(ReadOnlySpanElements.TryGetReadOnlySpanElement(
            new CreateSpanFixture(CreateSpanFault.MultipleReturnArguments).Span, out _));
    }
}
