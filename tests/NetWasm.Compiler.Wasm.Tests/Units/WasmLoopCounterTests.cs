// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmLoopCounterTests
{
    // One i32 local; i32.const 3; drop; loop (loop (block end) end) end; end.
    [Fact]
    public void NestedLoopsCountButNotALoopByteInAnOperand()
    {
        var counter = new WasmLoopCounter();

        Assert.Equal(2, counter.Count(
            [0x01, 0x01, 0x7F, 0x41, 0x03, 0x1A, 0x03, 0x40, 0x03, 0x40, 0x02, 0x40, 0x0B, 0x0B, 0x0B, 0x0B]));
        Assert.Equal(0, counter.Count([0x00, 0x41, 0x03, 0x1A, 0x0B]));
    }

    [Fact]
    public void AnUndecodableInstructionThrows()
    {
        Assert.Throws<InvalidDataException>(() => new WasmLoopCounter().Count([0x00, 0xFD]));
    }
}
