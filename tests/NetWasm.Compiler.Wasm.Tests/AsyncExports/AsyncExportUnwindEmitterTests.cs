// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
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

        Emitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)), export).Emit(
            code, export, frame, () => Mark(code, 70));

        string[] leave = references ? ["get 15", "RootFrameLeave"] : [];
        Assert.Equal(
        [
            zero, "i32 0", "ExceptionFrameEnter", "set 14", "block", "block", "try 0", "i32 70", "end", .. leave,
            "get 14", "ExceptionFrameLeave", "br 1", "end", "get 14", "ExceptionFrameUnwind", "throw 0", "end",
        ], Words(code));
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        var layouts = new RecordingLayoutProvider();
        var runtime = new Runtime(Export().RuntimeImports);
        var exceptions = new ExceptionPayloadBlockEmitter(layouts);
        Assert.Throws<ArgumentNullException>("layouts", () => new AsyncExportUnwindEmitter(null!, runtime, exceptions));
        Assert.Throws<ArgumentNullException>("runtime", () => new AsyncExportUnwindEmitter(layouts, null!, exceptions));
        Assert.Throws<ArgumentNullException>("exceptions", () => new AsyncExportUnwindEmitter(layouts, runtime, null!));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var export = Export();
        var emitter = Emitter(new RecordingLayoutProvider(), export);
        var code = new RecordingInstructionWriter();
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, export, Frame(), static () => { }));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, null!, Frame(), static () => { }));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, export, null!, static () => { }));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, export, Frame(), null!));
    }

    private static AsyncExportUnwindEmitter Emitter(RecordingLayoutProvider layouts, AsyncExport export) =>
        new(layouts, new Runtime(export.RuntimeImports), new ExceptionPayloadBlockEmitter(layouts));
}
