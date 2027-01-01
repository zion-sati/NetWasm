// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ValueTemporaryEmitterTests
{
    // Each kind has the temporary of its size, a floating value by its bits, and is loaded back as it was.
    [Theory]
    [InlineData(CliValueKind.I4, false, false, null, null)]
    [InlineData(CliValueKind.I8, false, true, null, null)]
    [InlineData(CliValueKind.F4, false, false, WasmOpcodes.I32ReinterpretF32, WasmOpcodes.F32ReinterpretI32)]
    [InlineData(CliValueKind.F8, false, true, WasmOpcodes.I64ReinterpretF64, WasmOpcodes.F64ReinterpretI64)]
    [InlineData(CliValueKind.NativeInt, false, false, null, null)]
    [InlineData(CliValueKind.NativeInt, true, true, null, null)]
    public void AValueWaitsInTheTemporaryOfItsSize(CliValueKind kind, bool memory64, bool eightBytes, byte? kept, byte? restored)
    {
        var context = CreateMethodEmissionContext();
        var temporary = (uint)(eightBytes ? context.NumericTemporaryI8 : context.NumericTemporaryI4);
        var temporaries = new ValueTemporarySelector(new ExpressionIntrinsicEmissionFixture(memory64).Layouts);
        var stored = new RecordingInstructionWriter();
        var loaded = new RecordingInstructionWriter();

        new ValueTemporaryStoreEmitter(temporaries).Emit(stored, context, kind);
        new ValueTemporaryLoadEmitter(temporaries).Emit(loaded, context, kind);

        Assert.Equal([.. Only(kept), Local(WasmOpcodes.LocalSet)], stored.ToInstructions());
        Assert.Equal([Local(WasmOpcodes.LocalGet), .. Only(restored)], loaded.ToInstructions());

        WasmInstruction Local(byte opcode) => WasmInstruction.WithOperand(opcode, WasmInstructionOperand.Unsigned(temporary));
        static WasmInstruction[] Only(byte? opcode) => opcode is { } value ? [WasmInstruction.NoOperand(value)] : [];
    }

    [Fact]
    public void TheyNeedTheirInputs()
    {
        Assert.Throws<ArgumentNullException>("layouts", () => new ValueTemporarySelector(null!));
        Assert.Throws<ArgumentNullException>("temporaries", () => new ValueTemporaryStoreEmitter(null!));
        Assert.Throws<ArgumentNullException>("temporaries", () => new ValueTemporaryLoadEmitter(null!));
    }
}
