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

public sealed class PackedSimdLaneCheckerTests
{
    [Theory]
    [InlineData(1, 16)]
    [InlineData(2, 8)]
    [InlineData(4, 4)]
    [InlineData(8, 2)]
    public void ALaneIndexAtOrPastTheLaneCountRaisesArgumentOutOfRange(int laneBytes, int laneCount)
    {
        var exceptions = new RecordingExceptions();
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.I4);

        new PackedSimdLaneChecker(exceptions).Check(call.Lowering(laneBytes), call.Code, 1);

        Assert.Equal(
            ["get a1", $"i32 {laneCount}", Op(WasmOpcodes.I32GreaterThanOrEqualUnsigned), Op(WasmOpcodes.If), Op(WasmOpcodes.End)],
            call.Emitted());
        Assert.Equal(
            [(ManagedExceptionKind.ArgumentOutOfRange, call.Instruction.Context.ManagedThrowFunction)],
            exceptions.Raised);
    }

    [Fact]
    public void RejectsAMissingEmitter() => Assert.Throws<ArgumentNullException>(() => new PackedSimdLaneChecker(null!));
}
