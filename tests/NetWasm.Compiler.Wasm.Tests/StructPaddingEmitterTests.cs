// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

// A value stored field by field writes its padding as zeros, in the widest stores that fit: 15 bytes after a byte and
// before a 16-aligned field are an 8-byte, a 4-byte, a 2-byte and a 1-byte store of zero.
public sealed class StructPaddingEmitterTests
{
    [Fact]
    public void PaddingIsZeroedInTheWidestStoresThatFit()
    {
        var assembly = new AssemblyIdentity("Padding");
        var shape = new StructResultShape(CliTypeIdentity.Named(assembly, "Fixture", "Padded", true),
        [
            new StructResultField(0, 1, CliTypeIdentity.Primitive("u1", CliValueKind.I4), CliValueKind.I4),
            new StructResultField(16, 8, CliTypeIdentity.Primitive("i8", CliValueKind.I8), CliValueKind.I8),
        ], 24);
        var code = new RecordingWriter();

        StructPaddingEmitter.Emit(code, WasmTargetLayout.Wasm32, shape,
            writer => writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(0))));

        Assert.Equal(
            [WasmOpcodes.I64Store, WasmOpcodes.I32Store, WasmOpcodes.I32Store16, WasmOpcodes.I32Store8],
            code.Instructions.Select(instruction => instruction.Opcode)
                .Where(opcode => opcode is WasmOpcodes.I64Store or WasmOpcodes.I32Store or WasmOpcodes.I32Store16 or WasmOpcodes.I32Store8));
        Assert.Single(code.Instructions, instruction => instruction.Opcode == WasmOpcodes.I64Constant);
        Assert.Equal(3, code.Instructions.Count(instruction => instruction.Opcode == WasmOpcodes.I32Constant));
        Assert.Throws<ArgumentNullException>(() => StructPaddingEmitter.Emit(null!, WasmTargetLayout.Wasm32, shape, _ => { }));
        Assert.Throws<ArgumentNullException>(() => StructPaddingEmitter.Emit(code, WasmTargetLayout.Wasm32, null!, _ => { }));
        Assert.Throws<ArgumentNullException>(() => StructPaddingEmitter.Emit(code, WasmTargetLayout.Wasm32, shape, null!));
    }

    private sealed class RecordingWriter : IWasmInstructionWriter
    {
        public List<WasmInstruction> Instructions { get; } = [];

        public void Write(WasmInstruction instruction) => Instructions.Add(instruction);
    }
}
