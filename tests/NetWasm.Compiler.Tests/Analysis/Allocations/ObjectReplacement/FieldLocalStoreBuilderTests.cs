// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class FieldLocalStoreBuilderTests
{
    [Theory]
    [InlineData("u1", 8, true)]
    [InlineData("bool", 8, true)]
    [InlineData("i1", 8, false)]
    [InlineData("u2", 16, true)]
    [InlineData("char", 16, true)]
    [InlineData("i2", 16, false)]
    public void ANarrowFieldsValueIsTruncatedFirst(string name, int bits, bool zeroExtends)
    {
        var code = new FieldLocalStoreBuilder(new FakeTypes()).Build(new(5, CliTypeIdentity.Primitive(name, CliValueKind.I4)));

        Assert.Equal(
            [
                (CilOperation.ConvertNumeric, new CilOperand.NumericConversion(bits, zeroExtends, false, false, false)),
                (CilOperation.StoreLocal, new CilOperand.Index(5)),
            ], code);
    }

    // Which takes an int as well, extending its sign.
    [Theory]
    [InlineData("nativeint")]
    [InlineData("nativeuint")]
    public void ANativeIntegersValueIsMadeOneFirst(string name) => Assert.Equal(
        [(CilOperation.ConvertNativeInt, new CilOperand.None()), (CilOperation.StoreLocal, new CilOperand.Index(5))],
        new FieldLocalStoreBuilder(new FakeTypes()).Build(new(5, CliTypeIdentity.Primitive(name, CliValueKind.NativeInt))));

    // An enum named by reference has its underlying type in its definition.
    [Fact]
    public void AnEnumIsAsNarrowAsItsUnderlyingType()
    {
        var types = new FakeTypes(new TypeDefinitionModel(PointKey, "Fixture", "Point", true, [], [])
        {
            IsEnum = true,
            EnumUnderlyingType = CliTypeIdentity.Primitive("u2", CliValueKind.I4),
        });

        Assert.Equal(2, new FieldLocalStoreBuilder(types).Build(new(5, Point)).Length);
    }

    [Fact]
    public void AnyOtherFieldsValueIsStoredAsItIs()
    {
        var builder = new FieldLocalStoreBuilder(new FakeTypes());

        Assert.Equal((CilOperation.StoreLocal, new CilOperand.Index(5)), Assert.Single(builder.Build(new(5, Int32))));
        Assert.Equal((CilOperation.StoreLocal, new CilOperand.Index(6)), Assert.Single(builder.Build(new(6, Point))));
        Assert.Throws<ArgumentNullException>(() => new FieldLocalStoreBuilder(null!));
    }
}
