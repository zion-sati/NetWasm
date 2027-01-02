// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Encoding;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class NumberConstantTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AConstantKeepsWhatItIsMadeOf(bool wide)
    {
        var number = new ProgramNumber(ProgramNumberKind.StringLiteral, 64).Plus(12);

        var constant = WasmInstruction.Constant(number, wide);
        var length = WasmInstruction.LengthConstant(Numbers.Type(5), Numbers.LastSubtype(11), wide);

        Assert.Equal(wide ? WasmOpcodes.I64Constant : WasmOpcodes.I32Constant, constant.Opcode);
        Assert.Equal(76, Written(constant, wide));
        Assert.Equal(new NumberConstant(number), constant.Operand.Number);
        Assert.Equal(constant.Opcode, length.Opcode);
        Assert.Equal(7, Written(length, wide));
        Assert.Equal(new NumberConstant(Numbers.LastSubtype(11)) { From = Numbers.Type(5) }, length.Operand.Number);
    }

    [Fact]
    public void ANumberCanBeTheUpperHalf()
    {
        var constant = WasmInstruction.UpperHalfConstant(Numbers.Type(3), 0xFFFF_FFFE);

        Assert.Equal(WasmOpcodes.I64Constant, constant.Opcode);
        Assert.Equal(0x3_FFFF_FFFE, constant.Operand.Signed64Value);
        Assert.Equal(new NumberConstant(Numbers.Type(3)) { Lower = 0xFFFF_FFFE }, constant.Operand.Number);
    }

    [Fact]
    public void APlainConstantHasNoNumber()
    {
        Assert.Null(WasmInstructionOperand.Signed(7).Number);
        Assert.Null(WasmInstructionOperand.Signed64(7).Number);
        Assert.Throws<ArgumentNullException>(() => WasmInstructionOperand.Signed(null!));
        Assert.Throws<ArgumentNullException>(() => WasmInstructionOperand.Signed64(null!));
    }

    private static long Written(WasmInstruction instruction, bool wide) =>
        wide ? instruction.Operand.Signed64Value : instruction.Operand.SignedValue;
}
