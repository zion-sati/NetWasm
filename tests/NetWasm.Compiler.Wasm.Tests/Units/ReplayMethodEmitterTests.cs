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

    // It keeps what the constructor threw the way the last compile's functions do.
    [Fact]
    public void AStaticConstructorsFunctionIsEmittedAgainstItToo()
    {
        var plan = new StaticInitializerFunctionPlan([], new(70, 6));
        var replay = BatchFixtures.Replay(_indices, EmitterTestSupport.CreateInstructionModuleTarget() with { ModuleData = ModuleDataPlan.Empty with { StaticInitializerFunctions = plan } });
        var initializer = new StaticInitializerFunction("App:0x06000001", 12, 11, 104);
        var emitted = new List<(StaticInitializerFunction, StaticInitializerFunctionPlan)>();
        using var emitter = new ReplayMethodEmitter(replay, BatchFixtures.Worker(staticInitializers: new Initializers(emitted)), new Bodies(null));

        var function = emitter.Emit(initializer);

        Assert.Equal(("static.initialize<App:0x06000001>", WasmFunctionType.Create(CliValueKind.Void)), (function.Name, function.Type));
        Assert.Equal([5], function.Body);
        Assert.Equal((initializer, plan), Assert.Single(emitted));
    }

    [Fact]
    public void TheFunctionThatRegistersAddedTypeObjectsIsEmittedAgainstItToo()
    {
        var added = new AddedTypeRegistrations([new(640, 2, 8)], null);
        var replay = BatchFixtures.Replay(_indices);
        var emitted = new List<(AddedTypeRegistrations, RuntimeImportSelection)>();
        using var emitter = new ReplayMethodEmitter(replay, BatchFixtures.Worker(addedTypeObjects: new TypeObjects(emitted)), new Bodies(null));

        var function = emitter.Emit(added);

        Assert.Equal((RuntimeInitializerFunctionAppender.AddedTypeObjects, WasmFunctionType.Create(CliValueKind.Void)), (function.Name, function.Type));
        Assert.Equal([6], function.Body);
        Assert.Equal((added, replay.Target.RuntimeImportSelection), Assert.Single(emitted));
    }

    [Fact]
    public void TheFunctionsThatCallAddedDelegatesAreEmittedAgainstItToo()
    {
        var added = new AddedDelegates([BatchFixtures.Instance()], new([], [], [], []), []);
        var replay = BatchFixtures.Replay(_indices);
        var delegates = new Delegates();
        using var emitter = new ReplayMethodEmitter(replay, BatchFixtures.Worker(addedDelegates: delegates), new Bodies(null));

        Assert.Same(delegates.Code, emitter.Emit(added));
        Assert.Same(added, delegates.Added);
        Assert.Same(replay.Target.StaticInitializerGuards, delegates.Guards);
        Assert.Same(_indices, delegates.Functions);
    }

    // A filter reads the frame of its method, which was written by this emitter, and publishes by the method's roots.
    [Fact]
    public void TheFunctionsOfAddedFiltersAreEmittedWithTheirMethodsFrames()
    {
        var added = new AddedFilters([], 30, 31);
        var replay = BatchFixtures.Replay(_indices);
        var filters = new Filters();
        var function = new WasmFunctionDefinition("Program_Run", WasmFunctionType.Create(CliValueKind.Void), [11]);
        var own = new MethodRootMap(BatchFixtures.Key, [], []);
        using var emitter = new ReplayMethodEmitter(replay, BatchFixtures.Worker(addedFilters: filters), new Bodies(function));
        emitter.Emit(Source);
        using var other = new ReplayMethodEmitter(replay, BatchFixtures.Worker(addedFilters: filters), new Bodies(function) { Environment = FilterEnvironmentLayout.Empty with { ParentRootMap = own } });
        other.Emit(Source);

        Assert.Same(filters.Code, emitter.Emit(added));
        Assert.Same(added, filters.Added);
        Assert.Same(replay.Target, filters.Target);
        Assert.Same(_indices, filters.Functions);
        Assert.Same(BatchFixtures.Roots, Assert.Single(filters.Bodies!).Environment.ParentRootMap);
        other.Emit(added);
        Assert.Same(own, Assert.Single(filters.Bodies!).Environment.ParentRootMap);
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

    private sealed class Filters : IAddedFilterFunctionEmitter
    {
        public AddedFilterCode Code { get; } = new([], null!);
        public AddedFilters? Added { get; private set; }
        public IReadOnlyCollection<ManagedBodyEmission>? Bodies { get; private set; }
        public InstructionModuleTarget? Target { get; private set; }
        public IFunctionIndexResolver? Functions { get; private set; }

        public AddedFilterCode Emit(AddedFilters added, IReadOnlyCollection<ManagedBodyEmission> bodies, InstructionModuleTarget target, IFunctionIndexResolver functions)
        {
            (Added, Bodies, Target, Functions) = (added, bodies, target, functions);
            return Code;
        }
    }

    private sealed class Delegates : IAddedDelegateFunctionEmitter
    {
        public AddedDelegateCode Code { get; } = new([], []);
        public AddedDelegates? Added { get; private set; }
        public IEntryLookup<string, StaticInitializerGuard>? Guards { get; private set; }
        public IFunctionIndexResolver? Functions { get; private set; }

        public AddedDelegateCode Emit(AddedDelegates added, IEntryLookup<string, StaticInitializerGuard> guards, IFunctionIndexResolver functions)
        {
            (Added, Guards, Functions) = (added, guards, functions);
            return Code;
        }
    }

    private sealed class TypeObjects(List<(AddedTypeRegistrations, RuntimeImportSelection)> emitted) : IAddedTypeObjectFunctionEmitter
    {
        public byte[] Emit(AddedTypeRegistrations added, RuntimeImportSelection imports)
        {
            emitted.Add((added, imports));
            return [6];
        }
    }

    private sealed class Initializers(List<(StaticInitializerFunction, StaticInitializerFunctionPlan)> emitted) : IStaticInitializerFunctionEmitter
    {
        public byte[] Emit(StaticInitializerFunction initializer, StaticInitializerFunctionPlan plan)
        {
            emitted.Add((initializer, plan));
            return [5];
        }
    }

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

        public FilterEnvironmentLayout Environment { get; init; } = FilterEnvironmentLayout.Empty;

        public InstructionModuleTarget? Target { get; private set; }

        public IFunctionIndexResolver? Indices { get; private set; }

        public ManagedBodyEmission Emit(ManagedBodyWorker worker, ManagedBodySource source, InstructionModuleTarget target, IFunctionIndexResolver indices)
        {
            (Emitted, Target, Indices) = (source, target, indices);
            return new(function ?? throw new NotSupportedException(), "body", Environment, null!);
        }
    }
}
