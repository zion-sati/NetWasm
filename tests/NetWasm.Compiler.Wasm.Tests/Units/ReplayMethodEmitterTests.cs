// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Tests.Batches;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class ReplayMethodEmitterTests
{
    private readonly IFunctionIndexResolver _indices = EmitterTestSupport.CreateFunctionIndexResolver();

    // The method is emitted against the last compile's module, whose indices and plans the replay holds.
    [Fact]
    public void AMethodIsEmittedAgainstTheLastCompilesModule()
    {
        var replay = BatchFixtures.Replay(_indices);
        var function = new WasmFunctionDefinition("Program_Run", WasmFunctionType.Create(CliValueKind.Void), [11]);
        var appender = new Appender(function);
        using var emitter = Emitter(replay, appender);

        var emitted = emitter.Emit(new("Program::Run"), BatchFixtures.Key, BatchFixtures.Method, BatchFixtures.Roots);

        Assert.Same(function, emitted);
        Assert.Same(replay.Target, appender.Target);
        Assert.Same(_indices, appender.FunctionIndices);
        Assert.Equal((new("Program::Run"), BatchFixtures.Key, BatchFixtures.Method, BatchFixtures.Roots), appender.Emitted);
    }

    // A method that fails leaves the worker's log closed, so nothing after it is taken for the method's.
    [Fact]
    public void AFailedMethodClosesItsLog()
    {
        var worker = BatchFixtures.Worker(ordinary: new Appender(null));
        using var emitter = new ReplayMethodEmitter(BatchFixtures.Replay(_indices), worker);

        Assert.Throws<NotSupportedException>(() =>
            emitter.Emit(new("Program::Run"), BatchFixtures.Key, BatchFixtures.Method, BatchFixtures.Roots));

        worker.Logger.BeginMethod(1);
    }

    [Fact]
    public void ItsWorkerIsDisposedWithIt()
    {
        using var owner = new BatchFixtures.Owner();

        new ReplayMethodEmitter(BatchFixtures.Replay(_indices), BatchFixtures.Worker(owner: owner)).Dispose();

        Assert.True(owner.Disposed);
    }

    [Fact]
    public void AnEmitterNeedsAReplay() => Assert.Throws<ArgumentNullException>(() =>
        new ReplayMethodEmitterFactory(NullLogger<WasmModuleEmitterFactory>.Instance).Create(
            null!, null!, null!, null!, null!, null!, null!, null!, WasmTarget.Wasm32));

    private static ReplayMethodEmitter Emitter(UnitReplay replay, Appender appender) =>
        new(replay, BatchFixtures.Worker(ordinary: appender));

    private sealed class Appender(WasmFunctionDefinition? function) : IManagedDefinitionFunctionAppender
    {
        public (ManagedMethodIdentity, EntityKey, StructuredMethod, MethodRootMap) Emitted { get; private set; }
        public InstructionModuleTarget? Target { get; private set; }
        public IFunctionIndexResolver? FunctionIndices { get; private set; }

        public void Append(IList<WasmFunctionDefinition> functions, IDictionary<string, FilterEnvironmentLayout> filterEnvironments,
            ICollection<ManagedMethodEmissionRecord> emissions, ManagedMethodIdentity callerIdentity, EntityKey methodKey,
            StructuredMethod structured, MethodRootMap rootMap, InstructionModuleTarget target, IFunctionIndexResolver functionIndices)
        {
            Emitted = (callerIdentity, methodKey, structured, rootMap);
            Target = target;
            FunctionIndices = functionIndices;
            functions.Add(function ?? throw new NotSupportedException());
        }
    }
}
