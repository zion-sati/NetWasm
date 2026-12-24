// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportParameterEmitterTests
{
    private static readonly JavaScriptValueFrame Converted = new(ImmutableSortedDictionary<int, JavaScriptValueSlot>.Empty.Add(0, new(Date, 8)), null, 16);

    // Every reference is converted and rooted in its slot before the next, as converting one can collect.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ReferencesAreConvertedIntoTheirRootSlots(WasmTarget target)
    {
        var frame = Frame(new Dictionary<int, AsyncExportReference> { [1] = new(Text, 0), [2] = new(Text, 1) }, parameterLocals: [0, 1, 3]);
        var (code, references, steps) = Emit(frame, target);

        var address = target == WasmTarget.Wasm64 ? "i64" : "i32";
        var size = WasmTargetLayout.For(target).ObjectReferenceSize;
        Assert.Equal(
        [
            "i32 2", "RootFrameEnter", "set 16",
            "i32 50", "get 16", "get 19", $"{address}.store +0",
            "i32 50", "get 16", $"{address} {size}", $"{address}.add", "get 19", $"{address}.store +0",
        ], code);
        Assert.Equal([(Text, 1, 19, 17, 18, OptionalFunctionIndex.At(7)), (Text, 3, 19, 17, 18, OptionalFunctionIndex.At(7))], references.Emitted);
        Assert.Empty(steps.Steps);
    }

    [Fact]
    public void ConvertedValuesAreEnteredIntoTheirFrame()
    {
        var frame = Frame(converted: Converted, parameterLocals: [0]);
        var (code, _, steps) = Emit(frame, WasmTarget.Wasm32);

        Assert.Equal(["i32 1"], code);
        var enter = Assert.IsType<JavaScriptValueFrameEnter>(Assert.Single(steps.Steps));
        Assert.Equal((Converted, 16, Interop), (enter.Frame, enter.FrameLocal, enter.Interop));
        Assert.Equal(frame.ParameterLocals, enter.ParameterLocals);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var export = Export();
        var emitter = Emitter(new RecordingLayoutProvider(), export, new References(), new ValueFrameSteps());
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, export, Frame(), default));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(new RecordingInstructionWriter(), null!, Frame(), default));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(new RecordingInstructionWriter(), export, null!, default));
    }

    private static (string[] Code, References References, ValueFrameSteps Steps) Emit(AsyncExportFrame frame, WasmTarget target)
    {
        var export = Export();
        var (references, steps, code) = (new References(), new ValueFrameSteps(), new RecordingInstructionWriter());
        Emitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)), export, references, steps).Emit(code, export, frame, OptionalFunctionIndex.At(7));
        return (Words(code), references, steps);
    }

    private static AsyncExportParameterEmitter Emitter(
        RecordingLayoutProvider layouts, AsyncExport export, References references, ValueFrameSteps steps) =>
        new(layouts, new Runtime(export.RuntimeImports), references, steps);

    // Marks 50 where a reference is converted.
    private sealed class References : IJavaScriptReferenceArgumentEmitter
    {
        public List<(CliTypeIdentity Type, int Parameter, int Destination, int TemporaryI4, int ObjectTemporary, OptionalFunctionIndex Throw)> Emitted
        {
            get;
        } = [];

        public void Emit(IWasmInstructionWriter code, CliTypeIdentity type, int handleParameter, int destination, int temporaryI4, int objectTemporary,
            InteropMarshallingTarget target, OptionalFunctionIndex throwFunction)
        {
            Emitted.Add((type, handleParameter, destination, temporaryI4, objectTemporary, throwFunction));
            Mark(code, 50);
        }
    }
}
