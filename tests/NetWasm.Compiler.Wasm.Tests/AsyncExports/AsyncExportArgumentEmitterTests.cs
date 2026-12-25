// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.AsyncExports.AsyncExportFixtures;

namespace NetWasm.Compiler.Wasm.Tests.AsyncExports;

public sealed class AsyncExportArgumentEmitterTests
{
    // A reference is read from its root, a converted value's address goes through its convention, and the rest is passed on.
    [Theory]
    [InlineData(WasmTarget.Wasm32, "i32.load +4")]
    [InlineData(WasmTarget.Wasm64, "i64.load +8")]
    public void EachParameterIsReadFromWhereItIsKept(WasmTarget target, string load)
    {
        var frame = Frame(new Dictionary<int, AsyncExportReference> { [0] = new(Text, 1) },
            new(ImmutableSortedDictionary<int, JavaScriptValueSlot>.Empty.Add(1, new(Date, 8)), null, 16), parameterLocals: [0, 1, 2]);
        var (steps, arguments, code) = (new ValueFrameSteps(), new Arguments(), new RecordingInstructionWriter());

        new AsyncExportArgumentEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)), steps, arguments).Emit(
            code, Export(parameters: [Text, Date, Number]), frame, Functions());

        Assert.Equal(["get 15", load, "i32 2", "get 2"], Words(code));
        Assert.Equal(new JavaScriptValueFrameAddress(19, 8), Assert.Single(steps.Steps));
        Assert.Equal(Date, Assert.Single(arguments.Parameters));
    }

    [Fact]
    public void WithoutConvertedValuesTheParametersArePassedOn()
    {
        var code = new RecordingInstructionWriter();
        new AsyncExportArgumentEmitter(new RecordingLayoutProvider(), new ValueFrameSteps(), new Arguments()).Emit(
            code, Export(parameters: [Number, Number]), Frame(parameterLocals: [0, 1]), Functions());

        Assert.Equal(["get 0", "get 1"], Words(code));
    }

    [Fact]
    public void AFactoryMakesTheArguments()
    {
        var code = new RecordingInstructionWriter();
        new AsyncExportArgumentEmitter(new RecordingLayoutProvider(), new ValueFrameSteps(), new Arguments()).Emit(
            code, Export(factory: true, parameters: [Text]), Frame(), Functions());

        Assert.Equal([$"call {ArgumentFactory}"], Words(code));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var emitter = new AsyncExportArgumentEmitter(new RecordingLayoutProvider(), new ValueFrameSteps(), new Arguments());
        var code = new RecordingInstructionWriter();
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, Export(), Frame(), Functions()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, null!, Frame(), Functions()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, Export(), null!, Functions()));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(code, Export(), Frame(), null!));
    }

    private sealed class Arguments : IValueTypeArgumentConventionFactory, IValueTypeArgumentConvention
    {
        public List<CliTypeIdentity?> Parameters { get; } = [];

        public IValueTypeArgumentConvention Create(CliTypeIdentity? parameterType)
        {
            Parameters.Add(parameterType);
            return this;
        }

        public void Emit(IWasmInstructionWriter code, Action<IWasmInstructionWriter> emitValue, ValueTypeArgument argument)
        {
            Assert.Equal(new(), argument);
            emitValue(code);
        }
    }
}
