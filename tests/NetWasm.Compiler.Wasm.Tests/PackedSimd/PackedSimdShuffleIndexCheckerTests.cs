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

public sealed class PackedSimdShuffleIndexCheckerTests
{
    // An index is past 31 when any of its upper three bits is set.
    [Fact]
    public void AnIndexPastBothVectorsRaisesArgumentOutOfRange()
    {
        var exceptions = new RecordingExceptions();
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.V128, CliValueKind.V128);

        new PackedSimdShuffleIndexChecker(exceptions).Check(call.Lowering(shape: PackedSimdShape.Shuffle), call.Code, 2);

        Assert.Equal(
            [
                "get a2", Const(Enumerable.Repeat((byte)0xE0, 16).ToArray()), Simd(V128And), Simd(V128AnyTrue), Op(WasmOpcodes.If),
                Op(WasmOpcodes.End),
            ],
            call.Emitted());
        Assert.Equal(
            [(ManagedExceptionKind.ArgumentOutOfRange, call.Instruction.Context.ManagedThrowFunction)],
            exceptions.Raised);
    }

    [Fact]
    public void RejectsAMissingEmitter() => Assert.Throws<ArgumentNullException>(() => new PackedSimdShuffleIndexChecker(null!));
}
