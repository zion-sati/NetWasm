// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

public sealed class NarrowingConversionSelectorTests
{
    private static readonly NarrowingConversionSelector Selector = new();

    [Theory]
    [InlineData("u1", 8, true)]
    [InlineData("bool", 8, true)]
    [InlineData("i1", 8, false)]
    [InlineData("u2", 16, true)]
    [InlineData("char", 16, true)]
    [InlineData("i2", 16, false)]
    public void ANarrowTypeConvertsToItsWidth(string name, int bits, bool zeroExtends)
    {
        var conversion = Selector.Select(CliTypeIdentity.Primitive(name, CliValueKind.I4))!;
        Assert.Equal(CilOperation.ConvertNumeric, conversion.Operation);
        Assert.Equal(new CilOperand.NumericConversion(bits, zeroExtends, false, false, false), conversion.Operand);
    }

    [Theory]
    [InlineData("i4", CliValueKind.I4)]
    [InlineData("u4", CliValueKind.I4)]
    [InlineData("i8", CliValueKind.I8)]
    [InlineData("f8", CliValueKind.F8)]
    public void AFullWidthTypeNeedsNone(string name, CliValueKind kind) =>
        Assert.Null(Selector.Select(CliTypeIdentity.Primitive(name, kind)));

    [Fact]
    public void AReferenceNeedsNone() => Assert.Null(Selector.Select(CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference)));

    [Fact]
    public void RejectsAMissingType() => Assert.Throws<ArgumentNullException>(() => Selector.Select(null!));
}
