// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class ManagedBodyProviderTests
{
    private static readonly ManagedBodyEmission Emitted = BatchFixtures.Emission([0x00, 0x0B]);
    private static readonly ManagedBodyEmission Restored = BatchFixtures.Emission([0x00, 0x0B]);
    private readonly List<string> _calls = [];
    private readonly ManagedBodyProvider _provider;

    public ManagedBodyProviderTests()
    {
        var steps = new Steps(_calls);
        _provider = new(steps, steps, steps);
    }

    [Fact]
    public void WithoutARestorerTheBodyIsEmittedAndReplayed()
    {
        Assert.Same(Emitted, Provide(BatchFixtures.Worker()));
        Assert.Equal(["emit", "replay 5"], _calls);
    }

    [Fact]
    public void AStaleUnitIsEmitted()
    {
        Assert.Same(Emitted, Provide(BatchFixtures.Worker(restorer: new Restorer(_calls, null), verifies: true)));
        Assert.Equal(["restore Program::Run record", "emit", "replay 5"], _calls);
    }

    [Fact]
    public void AValidUnitIsTakenWithoutEmission()
    {
        Assert.Same(Restored, Provide(BatchFixtures.Worker(restorer: new Restorer(_calls, Restored))));
        Assert.Equal(["restore Program::Run record"], _calls);
    }

    [Fact]
    public void UnderVerificationAValidUnitIsComparedWithEmission()
    {
        Assert.Same(Restored, Provide(BatchFixtures.Worker(restorer: new Restorer(_calls, Restored), verifies: true)));
        Assert.Equal(["restore Program::Run record", "emit", "replay 5", "compare Program::Run"], _calls);
    }

    [Fact]
    public void AWorkerAndASourceAreRequired()
    {
        Assert.Throws<ArgumentNullException>("worker", () => _provider.Provide(null!, 0, null!, null!, null!));
        Assert.Throws<ArgumentNullException>("source", () => _provider.Provide(BatchFixtures.Worker(), 0, null!, null!, null!));
    }

    private ManagedBodyEmission Provide(ManagedBodyWorker worker) => _provider.Provide(worker, 5, BatchFixtures.Source(),
        EmitterTestSupport.CreateInstructionModuleTarget(), EmitterTestSupport.CreateFunctionIndexResolver());

    private sealed class Restorer(List<string> calls, ManagedBodyEmission? restored) : ICompiledUnitRestorer
    {
        public ManagedBodyEmission? Restore(string identity, string recordIdentity, StructuredMethod method,
            MethodRootMap rootMap, InstructionModuleTarget target)
        {
            Assert.Same(BatchFixtures.Method, method);
            Assert.Same(BatchFixtures.Roots, rootMap);
            calls.Add($"restore {identity} {recordIdentity}");
            return restored;
        }
    }

    private sealed class Steps(List<string> calls) : IRecordedBodyEmitter, IReplayedBodyVerifier, IRestoredBodyVerifier
    {
        public ManagedBodyEmission Emit(ManagedBodyWorker worker, ManagedBodySource source, InstructionModuleTarget target,
            IFunctionIndexResolver indices)
        {
            calls.Add("emit");
            return Emitted;
        }

        public void Verify(ManagedBodyWorker worker, int index, ManagedBodySource source, ManagedBodyEmission emitted)
        {
            Assert.Same(Emitted, emitted);
            calls.Add($"replay {index}");
        }

        public void Verify(string identity, ManagedBodyEmission restored, ManagedBodyEmission emitted)
        {
            Assert.Same(Restored, restored);
            Assert.Same(Emitted, emitted);
            calls.Add($"compare {identity}");
        }
    }
}
