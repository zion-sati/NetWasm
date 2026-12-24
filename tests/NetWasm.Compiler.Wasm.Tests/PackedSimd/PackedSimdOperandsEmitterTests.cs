// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Tests.PackedSimd;

using static NetWasm.Compiler.Wasm.Tests.PackedSimd.PackedSimdWords;

public sealed class PackedSimdOperandsEmitterTests
{
    private static readonly string SignBits = Const(0, 0, 0, 0, 0, 0, 0, 0x80, 0, 0, 0, 0, 0, 0, 0, 0x80);

    [Fact]
    public void ASimpleShapePushesItsOperandsThenTheInstruction()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.V128);

        new PackedSimdOperandsEmitter(memory: false).Emit(call.Lowering(opcode: 0x55), call.Code);

        Assert.Equal(["get a0", "get a1", Simd(0x55)], call.Emitted());
    }

    [Fact]
    public void AMemoryShapeEndsWithTheInstructionAndItsDefaultMemoryArgument()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.I4);

        new PackedSimdOperandsEmitter(memory: true).Emit(call.Lowering(opcode: 0x09, shape: PackedSimdShape.Memory), call.Code);

        Assert.Equal(["get a0", "simd 9 0 0"], call.Emitted());
    }

    [Fact]
    public void AnUnsignedComparisonFlipsTheSignOfEachOperand()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.V128);

        new PackedSimdOperandsEmitter(memory: false).Emit(call.Lowering(opcode: 0xd8, flipsSign: true), call.Code);

        Assert.Equal(
            ["get a0", SignBits, Simd(V128Xor), "get a1", SignBits, Simd(V128Xor), Simd(0xd8)],
            call.Emitted());
    }

    [Fact]
    public void AShapeWithoutOperandsIsOnlyTheInstruction()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128);

        new PackedSimdOperandsEmitter(memory: false).Emit(call.Lowering(opcode: 0x0c), call.Code);

        Assert.Equal([Simd(0x0c)], call.Emitted());
    }
}
