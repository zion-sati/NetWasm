// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class TrappingCheckEmitterTests
{
    // The module has no throw function to call.
    [Theory]
    [InlineData(ManagedExceptionKind.NullReference)]
    [InlineData(ManagedExceptionKind.Overflow)]
    [InlineData(ManagedExceptionKind.DispatchMiss)]
    public void AFailedCheckTraps(ManagedExceptionKind kind)
    {
        var writer = new RecordingInstructionWriter();

        new TrappingCheckEmitter().Emit(writer, kind, OptionalFunctionIndex.Missing);

        Assert.Equal(WasmOpcodes.Unreachable, Assert.Single(writer.ToInstructions()).Opcode);
        Assert.Throws<ArgumentNullException>(() => new TrappingCheckEmitter().Emit(null!, kind, OptionalFunctionIndex.Missing));
    }
}
