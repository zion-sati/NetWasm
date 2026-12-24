// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.PackedSimd.PackedSimdWords;

namespace NetWasm.Compiler.Wasm.Tests.PackedSimd;

public sealed class PackedSimdIsSupportedIntrinsicEmitterTests
{
    [Fact]
    public void PackedSimdIsSupportedEverywhere()
    {
        var call = PackedSimdCall.Of(CliValueKind.I4);

        new PackedSimdIsSupportedIntrinsicEmitter().Emit(call.Request, call.Code);

        Assert.Equal(["i32 1", $"set {call.NameOf(call.Request.Local(0, CliValueKind.I4))}"], call.Emitted());
    }
}
