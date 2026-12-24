// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class StaticFieldConstantLoadsTests
{
    // A narrow field reads the constant as its width stores it.
    [Theory]
    [InlineData("bool", 0x1_0180, 0x80)]
    [InlineData("u1", 0x1_0180, 0x80)]
    [InlineData("i1", 0x1_0180, -0x80)]
    [InlineData("char", 0x1_8000, 0x8000)]
    [InlineData("u2", 0x1_8000, 0x8000)]
    [InlineData("i2", 0x1_8000, -0x8000)]
    [InlineData("i4", 0x1_8000_0000, int.MinValue)]
    [InlineData("u4", 0x1_8000_0000, int.MinValue)]
    public void AnInt32LoadKeepsTheFieldsWidth(string name, long constant, int loaded)
    {
        var type = CliTypeIdentity.Primitive(name, CliValueKind.I4);

        AssertLoad(CilOperation.LoadInt32, new CilOperand.ConstantI4(loaded),
            StaticFieldConstantLoads.Load(false, type, CliValueKind.I4, constant, 0));
        Assert.Null(StaticFieldConstantLoads.Load(false, type, CliValueKind.I8, constant, 0));
    }

    [Theory]
    [InlineData("i8")]
    [InlineData("u8")]
    public void AnInt64LoadIsTheConstant(string name)
    {
        var type = CliTypeIdentity.Primitive(name, CliValueKind.I8);

        AssertLoad(CilOperation.LoadInt64, new CilOperand.ConstantI8(long.MinValue),
            StaticFieldConstantLoads.Load(false, type, CliValueKind.I8, long.MinValue, 0));
        Assert.Null(StaticFieldConstantLoads.Load(false, type, CliValueKind.I4, 1, 0));
    }

    [Fact]
    public void AFloatingPointLoadHasTheFieldsPrecision()
    {
        var (single, real) = (CliTypeIdentity.Primitive("f4", CliValueKind.F4), CliTypeIdentity.Primitive("f8", CliValueKind.F8));

        AssertLoad(CilOperation.LoadFloat32, new CilOperand.ConstantF4(0.1f),
            StaticFieldConstantLoads.Load(false, single, CliValueKind.F8, 0, 0.1));
        AssertLoad(CilOperation.LoadFloat64, new CilOperand.ConstantF8(0.1),
            StaticFieldConstantLoads.Load(false, real, CliValueKind.F8, 0, 0.1));
        Assert.Null(StaticFieldConstantLoads.Load(false, single, CliValueKind.I4, 0, 0.1));
        Assert.Null(StaticFieldConstantLoads.Load(false, real, CliValueKind.I4, 0, 0.1));
    }

    [Fact]
    public void AReferenceFieldLoadsNull()
    {
        var type = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

        AssertLoad(CilOperation.LoadNull, new CilOperand.None(),
            StaticFieldConstantLoads.Load(true, type, CliValueKind.ManagedReference, 0, 0));
        Assert.Null(StaticFieldConstantLoads.Load(true, type, CliValueKind.I4, 0, 0));
        Assert.Null(StaticFieldConstantLoads.Load(false, type, CliValueKind.ManagedReference, 0, 0));
    }

    [Fact]
    public void AStorageOfNoConstantHasNoLoad() =>
        Assert.Null(StaticFieldConstantLoads.Load(false, CliTypeIdentity.Primitive("native-int", CliValueKind.NativeInt),
            CliValueKind.NativeInt, 0, 0));

    // The stack holds a single as a double.
    [Theory]
    [InlineData(true, CliValueKind.I4, CliValueKind.ManagedReference)]
    [InlineData(false, CliValueKind.F4, CliValueKind.F8)]
    [InlineData(false, CliValueKind.I8, CliValueKind.I8)]
    public void AConstantIsHeldAsItsStackKind(bool reference, CliValueKind kind, CliValueKind held) =>
        Assert.Equal(held, StaticFieldConstantLoads.StackKind(reference, CliTypeIdentity.Primitive("value", kind)));

    private static void AssertLoad(CilOperation operation, CilOperand operand, CilInstruction? load)
    {
        Assert.NotNull(load);
        Assert.Equal((operation, operand), (load.Operation, load.Operand));
    }
}
