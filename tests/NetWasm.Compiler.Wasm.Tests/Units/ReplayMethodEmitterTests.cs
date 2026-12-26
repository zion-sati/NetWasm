// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Tests.Batches;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class ReplayMethodEmitterTests
{
    private static readonly ManagedBodySource Source = new(new("Program::Run"), "Program::Run", BatchFixtures.Method, BatchFixtures.Roots,
        BatchFixtures.Key, null);

    private readonly IFunctionIndexResolver _indices = EmitterTestSupport.CreateFunctionIndexResolver();

    // The method is emitted against the last compile's module, whose indices and plans the replay holds.
    [Fact]
    public void AMethodIsEmittedAgainstTheLastCompilesModule()
    {
        var replay = BatchFixtures.Replay(_indices);
        var function = new WasmFunctionDefinition("Program_Run", WasmFunctionType.Create(CliValueKind.Void), [11]);
        var bodies = new Bodies(function);
        using var emitter = new ReplayMethodEmitter(replay, BatchFixtures.Worker(), bodies);

        Assert.Same(function, emitter.Emit(Source));
        Assert.Same(replay.Target, bodies.Target);
        Assert.Same(_indices, bodies.Indices);
        Assert.Same(Source, bodies.Emitted);
    }

    [Fact]
    public void ADispatchFunctionIsEmittedAgainstItToo()
    {
        var replay = BatchFixtures.Replay(_indices);
        var plan = new SharedVirtualDispatchPlan(BatchFixtures.Instance(), []);
        var dispatches = new Dispatches(replay.Target, _indices, plan);
        using var emitter = new ReplayMethodEmitter(replay, BatchFixtures.Worker(sharedDispatches: dispatches), new Bodies(null));

        Assert.Same(dispatches.Function, emitter.Emit(plan));
    }

    // A method that fails leaves the worker's log closed, so nothing after it is taken for the method's.
    [Fact]
    public void AFailedMethodClosesItsLog()
    {
        var worker = BatchFixtures.Worker();
        using var emitter = new ReplayMethodEmitter(BatchFixtures.Replay(_indices), worker, new Bodies(null));

        Assert.Throws<NotSupportedException>(() => emitter.Emit(Source));

        worker.Logger.BeginMethod(1);
    }

    [Fact]
    public void ItsWorkerIsDisposedWithIt()
    {
        using var owner = new BatchFixtures.Owner();

        new ReplayMethodEmitter(BatchFixtures.Replay(_indices), BatchFixtures.Worker(owner: owner), new Bodies(null)).Dispose();

        Assert.True(owner.Disposed);
    }

    [Fact]
    public void AnEmitterNeedsAReplay() => Assert.Throws<ArgumentNullException>(() =>
        new ReplayMethodEmitterFactory(new Bodies(null), NullLogger<WasmModuleEmitterFactory>.Instance).Create(
            null!, null!, null!, null!, null!, null!, null!, null!, WasmTarget.Wasm32));

    private sealed class Dispatches(InstructionModuleTarget target, IFunctionIndexResolver indices, SharedVirtualDispatchPlan plan) : ISharedVirtualDispatchFunctionAppender
    {
        public WasmFunctionDefinition Function { get; } = new("dispatch", WasmFunctionType.Create(CliValueKind.Void), [11]);

        public void Append(IList<WasmFunctionDefinition> functions, ImmutableArray<SharedVirtualDispatchPlan> dispatches,
            IEntryLookup<string, StaticInitializerGuard> staticInitializerGuards, IFunctionIndexResolver functionIndices)
        {
            Assert.Equal([plan], dispatches);
            Assert.Same(target.StaticInitializerGuards, staticInitializerGuards);
            Assert.Same(indices, functionIndices);
            functions.Add(Function);
        }
    }

    private sealed class Bodies(WasmFunctionDefinition? function) : ISingleBodyEmitter
    {
        public ManagedBodySource? Emitted { get; private set; }

        public InstructionModuleTarget? Target { get; private set; }

        public IFunctionIndexResolver? Indices { get; private set; }

        public ManagedBodyEmission Emit(ManagedBodyWorker worker, ManagedBodySource source, InstructionModuleTarget target, IFunctionIndexResolver indices)
        {
            (Emitted, Target, Indices) = (source, target, indices);
            return new(function ?? throw new NotSupportedException(), "", null!, null!);
        }
    }
}
