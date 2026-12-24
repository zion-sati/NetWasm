// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportUnwindEmitterTests
{
    // The body's own argument frame is left only when it returns: a failure unwinds to the exception frame's mark.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "i32 0", false)]
    [InlineData(WasmTarget.Wasm64, "i64 0", false)]
    [InlineData(WasmTarget.Wasm32, "i32 0", true)]
    public void AFailureUnwindsEveryFrameAndGoesOn(WasmTarget target, string zero, bool references)
    {
        var export = Export();
        var code = new RecordingInstructionWriter();
        var frame = references ? Frame(new Dictionary<int, AsyncExportReference> { [0] = new(Text, 0) }) : Frame();

        new AsyncExportUnwindEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)), new Runtime(export.RuntimeImports)).Emit(
            code, export, frame, () => Mark(code, 70));

        string[] leave = references ? ["get 16", "RootFrameLeave"] : [];
        Assert.Equal(
        [
            zero, "i32 0", "ExceptionFrameEnter", "set 15", "block", "block", "try", "i32 70", "end", .. leave,
            "get 15", "ExceptionFrameLeave", "br 1", "end", "get 15", "ExceptionFrameUnwind", "rethrow", "end",
        ], Words(code));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var export = Export();
        var emitter = new AsyncExportUnwindEmitter(new RecordingLayoutProvider(), new Runtime(export.RuntimeImports));
        var code = new RecordingInstructionWriter();
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, export, Frame(), static () => { }));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, null!, Frame(), static () => { }));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, export, null!, static () => { }));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, export, Frame(), null!));
    }
}
