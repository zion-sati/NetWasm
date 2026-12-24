// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

public sealed class IntegerConstantReaderTests
{
    // The operand is the code's last instruction; null when it pushes no integer constant.
    [Theory]
    [InlineData("ldc.i4 5", 5L, CliValueKind.I4, 1)]
    [InlineData("ldc.i4 -1", -1L, CliValueKind.I4, 1)]
    [InlineData("ldc.i8 large", 1L << 40, CliValueKind.I8, 1)]
    [InlineData("ldc.i4 -1, conv.i8", -1L, CliValueKind.I8, 0)]
    // conv.u8 zero-extends, so -1 becomes 2^32 - 1.
    [InlineData("ldc.i4 -1, conv.u8", 4294967295L, CliValueKind.I8, 0)]
    [InlineData("ldc.i4 -1, conv.i", -1L, CliValueKind.NativeInt, 0)]
    [InlineData("ldc.i4 7, conv.u", 7L, CliValueKind.NativeInt, 0)]
    // conv.u of a negative value is 2^32 or 2^64 less, as wide as the target's native int.
    [InlineData("ldc.i4 -1, conv.u", null, CliValueKind.I4, 0)]
    [InlineData("ldc.i4 3, conv.i4", null, CliValueKind.I4, 0)]
    [InlineData("ldloc, conv.i8", null, CliValueKind.I4, 0)]
    [InlineData("conv.i8 first", null, CliValueKind.I4, 0)]
    [InlineData("ldloc", null, CliValueKind.I4, 0)]
    public void ReadsTheConstantTheOperandPushes(string code, long? value, CliValueKind kind, int first)
    {
        var instructions = Code(code);

        var constant = new IntegerConstantReader().Read(instructions, instructions.Length - 1);

        Assert.Equal(value is { } expected ? new IntegerConstant(expected, kind, first) : null, constant);
    }

    private static ImmutableArray<CilInstruction> Code(string code) => (code switch
    {
        "ldc.i4 5" => new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.LoadInt32, 5),
        "ldc.i4 -1" => new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.LoadInt32, -1),
        "ldc.i8 large" => new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(1L << 40)),
        "ldc.i4 -1, conv.i8" => new CilBuilder().Op(CilOperation.LoadInt32, -1).Op(CilOperation.ConvertInt64),
        "ldc.i4 -1, conv.u8" => new CilBuilder().Op(CilOperation.LoadInt32, -1).Op(CilOperation.ConvertInt64Unsigned),
        "ldc.i4 -1, conv.i" => new CilBuilder().Op(CilOperation.LoadInt32, -1).Op(CilOperation.ConvertNativeInt),
        "ldc.i4 7, conv.u" => new CilBuilder().Op(CilOperation.LoadInt32, 7).Op(CilOperation.ConvertNativeUInt),
        "ldc.i4 -1, conv.u" => new CilBuilder().Op(CilOperation.LoadInt32, -1).Op(CilOperation.ConvertNativeUInt),
        "ldc.i4 3, conv.i4" => new CilBuilder().Op(CilOperation.LoadInt32, 3).Op(CilOperation.ConvertInt32),
        "ldloc, conv.i8" => new CilBuilder().Local(CilOperation.LoadLocal, 0).Op(CilOperation.ConvertInt64),
        "conv.i8 first" => new CilBuilder().Op(CilOperation.ConvertInt64),
        "ldloc" => new CilBuilder().Local(CilOperation.LoadLocal, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(code)),
    }).Build();
}
