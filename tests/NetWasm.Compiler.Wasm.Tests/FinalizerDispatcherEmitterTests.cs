// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class FinalizerDispatcherEmitterTests
{
    private static readonly RuntimeImportSelection Selection = new(
        WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: true, IncludeFinalization: true);

    private readonly RecordingUnhandledExceptionBoundary _boundary = new();

    [Fact]
    public void ADispatcherWithoutFinalizersIsEmpty()
    {
        var body = CreateEmitter(out var indices).Emit([], Selection, indices);

        Assert.Equal([0, WasmOpcodes.End], body);
        Assert.Null(_boundary.Boundary);
    }

    // Nothing that waits for a finalizer sees its exception, so the boundary is within the program.
    [Fact]
    public void AFinalizerRunsThroughItsPlannedIndexWithinTheBoundary()
    {
        var emitter = CreateEmitter(out var indices);

        var body = emitter.Emit([new(9, Finalizer())], Selection, indices);

        Assert.True(body.AsSpan().IndexOf(new byte[] { WasmOpcodes.LocalGet, 0, WasmOpcodes.Call, 30 }) >= 0);
        Assert.Equal(
            new UnhandledExceptionBoundary(Selection, FirstLocal: 2, CliValueKind.Void, ResultLocal: 0, WithinProgram: true),
            _boundary.Boundary);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        var layouts = new RecordingLayoutProvider();
        var writers = new GeneratedFunctionWriterFactory();
        var dispatch = new KeyedDispatchEmitter(new ProgramNumberOrderer());
        Assert.Throws<ArgumentNullException>("layouts", () => new FinalizerDispatcherEmitter(null!, writers, dispatch, _boundary));
        Assert.Throws<ArgumentNullException>("writers", () => new FinalizerDispatcherEmitter(layouts, null!, dispatch, _boundary));
        Assert.Throws<ArgumentNullException>("keyedDispatch", () => new FinalizerDispatcherEmitter(layouts, writers, null!, _boundary));
        Assert.Throws<ArgumentNullException>("unhandledExceptions", () => new FinalizerDispatcherEmitter(layouts, writers, dispatch, null!));
        var emitter = CreateEmitter(out var indices);
        Assert.Throws<ArgumentNullException>("finalizableTypes", () => emitter.Emit(null!, Selection, indices));
        Assert.Throws<ArgumentNullException>("functionIndices", () => emitter.Emit([], Selection, null!));
    }

    private static MethodInstanceModel Finalizer()
    {
        var method = new FakeProgram().GetMethod(EntryKey);
        return new(
            method,
            CliTypeIdentity.GenericInstantiation(
                CliTypeIdentity.Named(Assembly, "Test", "Type`1", false),
                [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]),
            [],
            method.Signature);
    }

    private FinalizerDispatcherEmitter CreateEmitter(out FunctionIndexResolver indices)
    {
        var map = new FunctionIndexMap(
            [],
            ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add(Finalizer().CanonicalName, new(30)),
            [],
            []);
        indices = new FunctionIndexResolver(new FakeProgram(), new FakeProgram(), map);
        return new(new RecordingLayoutProvider(), new GeneratedFunctionWriterFactory(), new KeyedDispatchEmitter(new ProgramNumberOrderer()), _boundary);
    }
}
