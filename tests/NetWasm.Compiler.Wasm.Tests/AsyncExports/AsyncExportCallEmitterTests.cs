// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportCallEmitterTests
{
    [Fact]
    public void AReturnedTaskIsKept()
    {
        Assert.Equal(["i32 60", $"call {Method}", "set 10"], Emit(Export(), Frame()).Code);
    }

    // The value task is written into a frame of its size, AsTask makes the task from it, and the frame is left.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "i32 12")]
    [InlineData(WasmTarget.Wasm64, "i64 12")]
    public void AReturnedValueTaskIsMadeATask(WasmTarget target, string size)
    {
        var (code, results) = Emit(Export(valueTask: true), Frame(resultFields: [CliValueKind.I4, CliValueKind.I8]), target);

        Assert.Equal([size, "ValueFrameEnter", "set 13", "get 13", "i32 60", $"call {Method}", "get 13", $"call {AsTask}", "set 10", "get 13", "ValueFrameLeave"], code);
        Assert.Equal(ReturnedValueTask, results.Returned);
        // The frame's twelve locals end with the two fields'.
        Assert.Equal([20, 21], results.Site!.Locals.For(new(ReturnedValueTask, [new(0, 4, Number, CliValueKind.I4), new(8, 8, Number, CliValueKind.I8)], 16)));
        Assert.False(results.Site.InLanes);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var export = Export();
        var emitter = Emitter(export, new RecordingLayoutProvider(), new Results());
        var code = new RecordingInstructionWriter();
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, export, Frame(), Functions()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, null!, Frame(), Functions()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, export, null!, Functions()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, export, Frame(), null!));
    }

    private static (string[] Code, Results Results) Emit(AsyncExport export, AsyncExportFrame frame, WasmTarget target = WasmTarget.Wasm32)
    {
        var (results, code) = (new Results(), new RecordingInstructionWriter());
        Emitter(export, new RecordingLayoutProvider(WasmTargetLayout.For(target), valueSize: 12), results).Emit(code, export, frame, Functions());
        return (Words(code), results);
    }

    private static AsyncExportCallEmitter Emitter(AsyncExport export, RecordingLayoutProvider layouts, Results results) =>
        new(layouts, layouts, new Runtime(export.RuntimeImports), new Arguments(), results);

    // Marks 60 where the arguments are pushed.
    private sealed class Arguments : IAsyncExportArgumentEmitter
    {
        public void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, IFunctionIndexResolver functionIndices) => Mark(code, 60);
    }

    private sealed class Results : IValueTypeResultConventionFactory, IValueTypeResultConvention
    {
        public CliTypeIdentity? Returned { get; private set; }
        public ValueTypeResultSite? Site { get; private set; }
        public ImmutableArray<CliValueKind> FieldLocalKinds => [];

        public IValueTypeResultConvention Create(CliTypeIdentity returnType)
        {
            Returned = returnType;
            return this;
        }

        public void Emit(IWasmInstructionWriter code, Action<IWasmInstructionWriter> emitDestination, ValueTypeResultSite site,
            Action<IWasmInstructionWriter> emitCall)
        {
            Site = site;
            emitDestination(code);
            emitCall(code);
        }
    }
}
