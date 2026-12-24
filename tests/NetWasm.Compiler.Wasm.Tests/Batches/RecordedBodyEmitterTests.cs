// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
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
        var emitter = new RecordedBodyEmitter(new BatchFixtures.SingleBodies((_, view, viewIndices) =>
        {
            Assert.NotSame(target, view);
            Assert.IsType<RecordingFunctionIndexResolver>(viewIndices);
            view.FinalizableTypeIds.Contains(asked++);
            return BatchFixtures.Emission([0x0B]);
        }));
        var worker = BatchFixtures.Worker(log);

        var first = emitter.Emit(worker, BatchFixtures.Source(), target, indices);
        var second = emitter.Emit(worker, BatchFixtures.Source(), target, indices);

        Assert.Equal(["7"], first.Dependencies.Where(query => query.Kind == UnitQueryKind.Finalizable).Select(query => query.Key));
        Assert.Equal(["8"], second.Dependencies.Where(query => query.Kind == UnitQueryKind.Finalizable).Select(query => query.Key));
        Assert.Contains(first.Dependencies, query => query.Kind == UnitQueryKind.TargetPlans);
    }

    [Fact]
    public void AWorkerIsRequired() => Assert.Throws<ArgumentNullException>("worker", () =>
        new RecordedBodyEmitter(new SingleBodyEmitter()).Emit(null!, null!, null!, null!));
}
