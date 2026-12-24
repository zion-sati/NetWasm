// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportHandleEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, "i32")]
    [InlineData(WasmTarget.Wasm64, "i64")]
    public void TheTaskIsRootedWhileItsHandleIsMade(WasmTarget target, string address)
    {
        var export = Export();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var (throws, code) = (new Throws(), new RecordingInstructionWriter());

        new AsyncExportHandleEmitter(layouts, new Runtime(export.RuntimeImports), CreateReferenceComparisons(layouts), throws).Emit(
            code, Frame(), export.RuntimeImports, OptionalFunctionIndex.At(7));

        Assert.Equal(
        [
            "get 10", $"{address}.eqz", "i32 80",
            "i32 1", "RootFrameEnter", "set 12", "get 12", "get 10", $"{address}.store +0",
            "get 10", "HandleNew", "set 11", "get 12", "RootFrameLeave",
            "get 11", "i32.eqz", "i32 80",
        ], Words(code));
        Assert.Equal([(ManagedExceptionKind.NullReference, OptionalFunctionIndex.At(7)), (ManagedExceptionKind.OutOfMemory, OptionalFunctionIndex.At(7))],
            throws.Thrown);
    }

    [Fact]
    public void NeedsCodeAndAFrame()
    {
        var export = Export();
        var layouts = new RecordingLayoutProvider();
        var emitter = new AsyncExportHandleEmitter(layouts, new Runtime(export.RuntimeImports), CreateReferenceComparisons(layouts), new Throws());
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, Frame(), export.RuntimeImports, default));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(new RecordingInstructionWriter(), null!, export.RuntimeImports, default));
    }

    // Marks 80 where a check can throw.
    private sealed class Throws : IConditionalExceptionEmitter
    {
        public List<(ManagedExceptionKind, OptionalFunctionIndex)> Thrown { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunction)
        {
            Thrown.Add((kind, throwFunction));
            Mark(code, 80);
        }
    }
}
