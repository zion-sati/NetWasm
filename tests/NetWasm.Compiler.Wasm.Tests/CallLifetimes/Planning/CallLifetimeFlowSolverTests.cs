// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;
using static NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning.PlanningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning;

// Candidate locals live at the end of each block, walking back from the exits, and the candidate locals whose value can
// come from a loop at the start of each, walking forward from the entry, each to the point nothing changes.
public sealed class CallLifetimeFlowSolverTests
{
    private readonly ImmutableHashSet<int> _candidates = [0];

    [Fact]
    public void ALocalReadAfterTheLoopIsLiveAtTheEndOfEveryBlockBeforeIt()
    {
        var flow = new CallLifetimeFlowSolver(new LiveLocalTransfer(), new LocalOriginTransfer()).Solve(LoopBody(), _candidates);

        Assert.Equal([0], flow.LiveOut[0]);
        Assert.Equal([0], flow.LiveOut[1]);
        Assert.Empty(flow.LiveOut[2]);
    }

    [Fact]
    public void AValueStoredInTheLoopReachesTheBlocksAfterItAndTheLoopItself()
    {
        var flow = new CallLifetimeFlowSolver(new LiveLocalTransfer(), new LocalOriginTransfer()).Solve(LoopBody(), _candidates);

        Assert.Empty(flow.OriginsIn[0]);
        Assert.Equal([0], flow.OriginsIn[1]);
        Assert.Equal([0], flow.OriginsIn[2]);
    }

    // The exits first and each block's instructions from its last: the order a backward flow needs.
    [Fact]
    public void LivenessWalksTheBlocksFromTheLastAndTheirInstructionsBackward()
    {
        var live = new RecordingLive();

        new CallLifetimeFlowSolver(live, new RecordingOrigins()).Solve(LoopBody(), _candidates);

        Assert.Equal([12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0], live.Offsets);
        Assert.All(live.Candidates, candidates => Assert.Same(_candidates, candidates));
    }

    [Fact]
    public void OriginsWalkTheBlocksFromTheFirstAndTheirInstructionsForwardAndSayWhichAreInTheLoop()
    {
        var origins = new RecordingOrigins();

        new CallLifetimeFlowSolver(new RecordingLive(), origins).Solve(LoopBody(), _candidates);

        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12], origins.Offsets);
        Assert.Equal([false, false, false, false, true, true, true, true, true, true, false, false, false], origins.InLoop);
        Assert.All(origins.Candidates, candidates => Assert.Same(_candidates, candidates));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var solver = new CallLifetimeFlowSolver(new LiveLocalTransfer(), new LocalOriginTransfer());

        Assert.Throws<ArgumentNullException>(() => new CallLifetimeFlowSolver(null!, new LocalOriginTransfer()));
        Assert.Throws<ArgumentNullException>(() => new CallLifetimeFlowSolver(new LiveLocalTransfer(), null!));
        Assert.Throws<ArgumentNullException>(() => solver.Solve(null!, _candidates));
        Assert.Throws<ArgumentNullException>(() => solver.Solve(LoopBody(), null!));
    }

    private sealed class RecordingLive : ILiveLocalTransfer
    {
        public List<int> Offsets { get; } = [];

        public List<ImmutableHashSet<int>> Candidates { get; } = [];

        public void Transfer(CilInstruction instruction, ImmutableHashSet<int> candidates, HashSet<int> live)
        {
            Offsets.Add(instruction.Offset);
            Candidates.Add(candidates);
        }
    }

    private sealed class RecordingOrigins : ILocalOriginTransfer
    {
        public List<int> Offsets { get; } = [];

        public List<bool> InLoop { get; } = [];

        public List<ImmutableHashSet<int>> Candidates { get; } = [];

        public void Transfer(CilInstruction instruction, ImmutableHashSet<int> candidates, HashSet<int> origins, bool inLoop)
        {
            Offsets.Add(instruction.Offset);
            InLoop.Add(inLoop);
            Candidates.Add(candidates);
        }
    }
}
