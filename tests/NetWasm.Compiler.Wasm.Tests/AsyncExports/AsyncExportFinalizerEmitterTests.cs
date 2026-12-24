// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportFinalizerEmitterTests
{
    [Fact]
    public void WhatAFinalizerThrewIsThrown()
    {
        var export = Export();
        var code = new RecordingInstructionWriter();

        new AsyncExportFinalizerEmitter(new Runtime(export.RuntimeImports), CreateReferenceComparisons(new RecordingLayoutProvider())).Emit(
            code, Frame(), export.RuntimeImports);

        Assert.Equal(["FinalizerSafepoint", "tee 14", "i32.eqz", "if", "else", "get 14", "throw 0", "end"], Words(code));
    }

    [Fact]
    public void NeedsCodeAndAFrame()
    {
        var export = Export();
        var emitter = new AsyncExportFinalizerEmitter(new Runtime(export.RuntimeImports), CreateReferenceComparisons(new RecordingLayoutProvider()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, Frame(), export.RuntimeImports));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(new RecordingInstructionWriter(), null!, export.RuntimeImports));
    }
}
