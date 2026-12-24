// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.Batches;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Batches;

public sealed class ReplayedBodyVerifierTests
{
    private readonly NetWasm.Compiler.Wasm.Emission.Planning.IFunctionIndexResolver _indices =
        EmitterTestSupport.CreateFunctionIndexResolver();

    [Fact]
    public void AWorkerWithoutAReplayEmitsNothingAgain()
    {
        var verifier = new ReplayedBodyVerifier(new BatchFixtures.SingleBodies((_, _, _) => throw new NotSupportedException()));

        verifier.Verify(BatchFixtures.Worker(), 0, BatchFixtures.Source(), BatchFixtures.Emission([0x0B]));
    }

    [Fact]
    public void ABodyReplayedAsEmittedIsCounted()
    {
        var units = BatchFixtures.Replay(_indices);
        var replay = BatchFixtures.Worker();
        var verifier = new ReplayedBodyVerifier(new BatchFixtures.SingleBodies((worker, target, indices) =>
        {
            Assert.Same(replay, worker);
            Assert.Same(units.Target, target);
            Assert.Same(_indices, indices);
            return BatchFixtures.Emission([0x00, 0x0B]);
        }));
        var worker = BatchFixtures.Worker(replay: new(replay, units));

        verifier.Verify(worker, 0, BatchFixtures.Source(), BatchFixtures.Emission([0x00, 0x0B]));
        verifier.Verify(worker, 1, BatchFixtures.Source(), BatchFixtures.Emission([0x00, 0x0B]));

        Assert.Equal("replayed 2, missed 0; ", units.Describe());
    }

    [Fact]
    public void AQueryTheAnswersDoNotHoldIsAMissAndNotAFailure()
    {
        var units = BatchFixtures.Replay(_indices);
        var verifier = new ReplayedBodyVerifier(new BatchFixtures.SingleBodies((_, _, _) =>
            throw new UnitReplayMissException("no answer")));
        var worker = BatchFixtures.Worker(replay: new(BatchFixtures.Worker(), units));

        verifier.Verify(worker, 0, BatchFixtures.Source(), BatchFixtures.Emission([0x0B]));
        // The first method's log ended, so the next can begin.
        verifier.Verify(worker, 1, BatchFixtures.Source(), BatchFixtures.Emission([0x0B]));

        Assert.Equal("replayed 0, missed 2 (first: no answer); ", units.Describe());
    }

    [Fact]
    public void AReplayedBodyThatDiffersFromEmissionFailsTheCompile()
    {
        var units = BatchFixtures.Replay(_indices);
        var verifier = new ReplayedBodyVerifier(new BatchFixtures.SingleBodies((_, _, _) =>
            BatchFixtures.Emission([0x00, 0x0B])));

        var failure = Assert.Throws<InvalidOperationException>(() => verifier.Verify(
            BatchFixtures.Worker(replay: new(BatchFixtures.Worker(), units)), 0, BatchFixtures.Source(),
            BatchFixtures.Emission([0x00, 0x01])));

        Assert.Equal("Replaying Program::Run against the last compile gave a body that differs from emission at byte 1.",
            failure.Message);
        Assert.Equal("replayed 0, missed 0; ", units.Describe());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var verifier = new ReplayedBodyVerifier(new SingleBodyEmitter());
        var worker = BatchFixtures.Worker(replay: new(BatchFixtures.Worker(), BatchFixtures.Replay(_indices)));

        Assert.Throws<ArgumentNullException>("worker", () => verifier.Verify(null!, 0, null!, null!));
        Assert.Throws<ArgumentNullException>("source", () => verifier.Verify(worker, 0, null!, null!));
        Assert.Throws<ArgumentNullException>("emitted", () => verifier.Verify(worker, 0, BatchFixtures.Source(), null!));
    }
}
