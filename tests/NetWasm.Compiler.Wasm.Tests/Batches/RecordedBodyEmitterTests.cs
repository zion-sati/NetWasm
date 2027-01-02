// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class RecordedBodyEmitterTests
{
    [Fact]
    public void WithoutALogTheBodyIsEmittedAgainstTheTargetItself()
    {
        var target = EmitterTestSupport.CreateInstructionModuleTarget();
        var indices = EmitterTestSupport.CreateFunctionIndexResolver();
        var given = BatchFixtures.Emission([0x0B]);
        var emitter = new RecordedBodyEmitter(new BatchFixtures.SingleBodies((_, view, viewIndices) =>
        {
            Assert.Same(target, view);
            Assert.Same(indices, viewIndices);
            return given;
        }));

        Assert.Same(given, emitter.Emit(BatchFixtures.Worker(), BatchFixtures.Source(), target, indices));
    }

    // Each method's log starts empty, so a body carries only what its own emission asked.
    [Fact]
    public void WithALogEachBodyCarriesTheQueriesItsEmissionMade()
    {
        var log = new UnitDependencyLog();
        var target = EmitterTestSupport.CreateInstructionModuleTarget();
        var indices = EmitterTestSupport.CreateFunctionIndexResolver();
        var asked = 7;
        string[] types = [.. Enumerable.Range(0, 9).Select(id => $"T{id}")];
        var emitter = new RecordedBodyEmitter(new BatchFixtures.SingleBodies((_, view, viewIndices) =>
        {
            Assert.NotSame(target, view);
            Assert.IsType<RecordingFunctionIndexResolver>(viewIndices);
            view.FinalizableTypes.Contains(new(CliTypeIdentity.Named(new("App"), "", types[asked], isValueType: false), Numbers.Type(asked++)));
            return BatchFixtures.Emission([0x0B]);
        }));
        var worker = BatchFixtures.Worker(log);

        var first = emitter.Emit(worker, BatchFixtures.Source(), target, indices);
        var second = emitter.Emit(worker, BatchFixtures.Source(), target, indices);

        Assert.Equal(["[App]T7"], first.Dependencies.Where(query => query.Kind == UnitQueryKind.Finalizable).Select(query => query.Key));
        Assert.Equal(["[App]T8"], second.Dependencies.Where(query => query.Kind == UnitQueryKind.Finalizable).Select(query => query.Key));
        Assert.Contains(first.Dependencies, query => query.Kind == UnitQueryKind.TargetPlans);
    }

    [Fact]
    public void BodiesAreRequired() => Assert.Throws<ArgumentNullException>("bodies", () => new RecordedBodyEmitter(null!));

    [Fact]
    public void AWorkerIsRequired() => Assert.Throws<ArgumentNullException>("worker", () =>
        new RecordedBodyEmitter(new SingleBodyEmitter()).Emit(null!, null!, null!, null!));
}
