// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class StackTraceFrameLocationEmitterTests
{
    // Zero says that the program has no such method or symbol: a frame that named one would show another method's name.
    [Theory]
    [InlineData(0, 1, "methodId")]
    [InlineData(1, 0, "symbolId")]
    public void AFrameNamesAMethodAndASymbol(int method, int symbol, string missing)
    {
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var emitter = new StackTraceFrameLocationEmitter(WasmRuntimeImports.CreateCatalog());

        Assert.Throws<ArgumentOutOfRangeException>(missing, () => emitter.Update(
            writer, new(ProgramNumberKind.MethodDescriptor, method), new(ProgramNumberKind.MethodDescriptor, symbol), default));

        Assert.Empty(writer.ToInstructions());
    }
}
