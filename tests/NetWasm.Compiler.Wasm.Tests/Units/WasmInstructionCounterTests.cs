// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmInstructionCounterTests
{
    // One i32 local, then i32.const 5 (an else byte as its operand), i32.const 11 (an end byte), drop, if, nop, else,
    // nop, end, end.
    [Fact]
    public void EndAndElseAreNotCountedNorAreTheirBytesAsOperands()
    {
        Assert.Equal(6, new WasmInstructionCounter().Count(
            [0x01, 0x01, 0x7F, 0x41, 0x05, 0x41, 0x0B, 0x1A, 0x04, 0x40, 0x01, 0x05, 0x01, 0x0B, 0x0B]));
    }

    [Fact]
    public void AnUndecodableInstructionThrows()
    {
        Assert.Throws<InvalidDataException>(() => new WasmInstructionCounter().Count([0x00, 0xFD]));
    }
}
