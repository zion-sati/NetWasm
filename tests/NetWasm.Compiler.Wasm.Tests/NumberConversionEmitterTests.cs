// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class NumberConversionEmitterTests
{
    // A number becomes the target's kind with its own sign; one of that kind already is left alone.
    [Theory]
    [InlineData("i1", CliValueKind.I4, CliValueKind.I4, null)]
    [InlineData("i2", CliValueKind.I4, CliValueKind.I8, WasmOpcodes.I64ExtendI32Signed)]
    [InlineData("char", CliValueKind.I4, CliValueKind.I8, WasmOpcodes.I64ExtendI32Unsigned)]
    [InlineData("u4", CliValueKind.I4, CliValueKind.I8, WasmOpcodes.I64ExtendI32Unsigned)]
    [InlineData("i4", CliValueKind.I4, CliValueKind.F4, WasmOpcodes.F32ConvertI32Signed)]
    [InlineData("u1", CliValueKind.I4, CliValueKind.F4, WasmOpcodes.F32ConvertI32Unsigned)]
    [InlineData("i4", CliValueKind.I4, CliValueKind.F8, WasmOpcodes.F64ConvertI32Signed)]
    [InlineData("u2", CliValueKind.I4, CliValueKind.F8, WasmOpcodes.F64ConvertI32Unsigned)]
    [InlineData("i8", CliValueKind.I8, CliValueKind.I4, WasmOpcodes.I32WrapI64)]
    [InlineData("u8", CliValueKind.I8, CliValueKind.I4, WasmOpcodes.I32WrapI64)]
    [InlineData("i8", CliValueKind.I8, CliValueKind.F4, WasmOpcodes.F32ConvertI64Signed)]
    [InlineData("u8", CliValueKind.I8, CliValueKind.F4, WasmOpcodes.F32ConvertI64Unsigned)]
    [InlineData("i8", CliValueKind.I8, CliValueKind.F8, WasmOpcodes.F64ConvertI64Signed)]
    [InlineData("u8", CliValueKind.I8, CliValueKind.F8, WasmOpcodes.F64ConvertI64Unsigned)]
    [InlineData("f4", CliValueKind.F4, CliValueKind.F8, WasmOpcodes.F64PromoteF32)]
    [InlineData("f8", CliValueKind.F8, CliValueKind.F8, null)]
    public void ANumberBecomesTheTargetsKind(string name, CliValueKind source, CliValueKind target, byte? expected)
    {
        var code = new RecordingInstructionWriter();

        new NumberConversionEmitter().Emit(code, CliTypeIdentity.Primitive(name, source), target);

        Assert.Equal(expected is { } opcode ? [WasmInstruction.NoOperand(opcode)] : [], code.ToInstructions().AsEnumerable());
    }
}
