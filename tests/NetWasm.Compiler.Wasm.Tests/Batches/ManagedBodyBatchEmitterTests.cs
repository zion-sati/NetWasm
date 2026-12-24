// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class ManagedBodyBatchEmitterTests
{
    private static readonly ManagedBodyEmission Body = BatchFixtures.Emission([0x0B]);
    private readonly InstructionModuleTarget _target = EmitterTestSupport.CreateInstructionModuleTarget();
    private readonly IFunctionIndexResolver _indices = EmitterTestSupport.CreateFunctionIndexResolver();

    [Fact]
    public void ADefinitionIsProvidedFromItsBodyAndRootsByKey()
    {
        var worker = BatchFixtures.Worker();
        var bodies = new Bodies();
        using var batch = new ManagedBodyBatchEmitter([worker], new Windows(), bodies);
        var consumed = new List<int>();

        batch.Emit([new ManagedDefinitionEmission(new("Program::Run"), BatchFixtures.Key)],
            new Dictionary<EntityKey, StructuredMethod> { [BatchFixtures.Key] = BatchFixtures.Method },
            new Dictionary<EntityKey, MethodRootMap> { [BatchFixtures.Key] = BatchFixtures.Roots },
            _target, _indices, (index, body) => { Assert.Same(Body, body); consumed.Add(index); });

        Assert.Equal(new ManagedBodySource(new("Program::Run"), BatchFixtures.Key.ToString(), BatchFixtures.Method,
            BatchFixtures.Roots, BatchFixtures.Key, null), bodies.Source);
        Assert.Equal([0], consumed);
    }

    [Fact]
    public void AConstructedMethodIsProvidedByItsCanonicalName()
    {
        var instance = BatchFixtures.Instance();
        var worker = BatchFixtures.Worker();
        var bodies = new Bodies();
        using var batch = new ManagedBodyBatchEmitter([worker], new Windows(), bodies);

        batch.Emit([new ManagedMethodIdentity("Program::Run")],
            new Dictionary<string, MethodInstanceModel> { ["Program::Run"] = instance },
            new Dictionary<string, StructuredMethod> { ["Program::Run"] = BatchFixtures.Method },
            new Dictionary<string, MethodRootMap> { ["Program::Run"] = BatchFixtures.Roots },
            _target, _indices, static (_, _) => { });

        Assert.Equal(new ManagedBodySource(new("Program::Run"), "Program::Run", BatchFixtures.Method,
            BatchFixtures.Roots, BatchFixtures.Key, instance), bodies.Source);
    }

    [Fact]
    public void TheBatchDisposesEveryWorker()
    {
        var owners = new[] { new BatchFixtures.Owner(), new BatchFixtures.Owner() };
        var batch = new ManagedBodyBatchEmitter([.. owners.Select(owner => BatchFixtures.Worker(owner: owner))],
            new Windows(), new Bodies());

        batch.Dispose();

        Assert.All(owners, owner => Assert.True(owner.Disposed));
    }

    private sealed class Windows : IBodyWindowRunner
    {
        public void Run(int count, Func<ManagedBodyWorker, int, ManagedBodyEmission> emit,
            Action<int, ManagedBodyEmission> consume, Action<int, IReadOnlyList<ManagedBodyEmission>>? prepare)
        {
            for (var index = 0; index < count; index++) consume(index, emit(null!, index));
        }
    }

    private sealed class Bodies : IManagedBodyProvider
    {
        public ManagedBodySource? Source { get; private set; }

        public ManagedBodyEmission Provide(ManagedBodyWorker worker, int index, ManagedBodySource source,
            InstructionModuleTarget target, IFunctionIndexResolver indices)
        {
            Source = source;
            return Body;
        }
    }
}
