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

// The candidate locals a calling instruction after the loops must find already stored: those whose value can come from a
// loop and that something reads after the call.
public sealed class CallLocalFinderTests
{
    private readonly ImmutableHashSet<int> _candidates = [0];

    // The loop's flow: local 0 is live at the end of the blocks before the read at 11, and its value comes from the loop
    // at the start of the loop and the block after it.
    private static CallLifetimeFlow Flow(HashSet<int>? originsAfter = null, HashSet<int>? liveAfter = null) => new(
        new Dictionary<int, HashSet<int>> { [0] = [0], [1] = [0], [2] = liveAfter ?? [] },
        new Dictionary<int, HashSet<int>> { [0] = [], [1] = [0], [2] = originsAfter ?? [0] });

    [Fact]
    public void ACallAfterTheLoopPreservesTheLoopsLocalThatIsReadAfterIt()
    {
        var calls = Finder(CallingInstructionClassifier.Instance).Find(LoopBody(), _candidates, Flow());

        Assert.Equal([10], calls.Keys.ToArray());
        Assert.Equal([0], calls[10].ToArray());
    }

    [Fact]
    public void NothingIsPreservedInsideTheLoop()
    {
        var calls = Finder(new CallsAt(8, 10)).Find(LoopBody(), _candidates, Flow());

        Assert.Equal([10], calls.Keys.ToArray());
    }

    [Fact]
    public void ALocalNoPathCarriesFromTheLoopIsNotPreserved() =>
        Assert.Empty(Finder(CallingInstructionClassifier.Instance).Find(LoopBody(), _candidates, Flow(originsAfter: [])));

    [Fact]
    public void ALocalNothingReadsAfterTheCallIsNotPreserved() =>
        Assert.Empty(Finder(new CallsAt(12)).Find(LoopBody(), _candidates, Flow()));

    [Fact]
    public void OnlyWhatTheClassifierCallsIsAPointToPreserveAt()
    {
        var calls = Finder(new CallsAt(4, 5)).Find(LoopBody(), _candidates, Flow());

        Assert.Empty(calls);
    }

    [Fact]
    public void SeveralLocalsAreListedInOrderAndOnlyThoseLiveAfterTheCall()
    {
        var live = new LiveAt(11, 5, 3);

        var calls = new CallLocalFinder(CallingInstructionClassifier.Instance, live, new LocalOriginTransfer())
            .Find(LoopBody(), _candidates, Flow(originsAfter: [9, 5, 3]));

        Assert.Equal([3, 5], calls[10].ToArray());
    }

    [Fact]
    public void ACallSeesTheOriginsFromBeforeItsOwnInstructionAndEveryStepIsOutsideALoop()
    {
        var origins = new RecordingOrigins();

        var calls = new CallLocalFinder(CallingInstructionClassifier.Instance, new LiveLocalTransfer(), origins)
            .Find(LoopBody(), _candidates, Flow());

        Assert.Equal([0], calls[10].ToArray());
        Assert.Equal([0, 1, 2, 3, 10, 11, 12], origins.Offsets);
        Assert.All(origins.InLoop, inLoop => Assert.False(inLoop));
        Assert.All(origins.Candidates, candidates => Assert.Same(_candidates, candidates));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var finder = Finder(CallingInstructionClassifier.Instance);

        Assert.Throws<ArgumentNullException>(() => new CallLocalFinder(null!, new LiveLocalTransfer(), new LocalOriginTransfer()));
        Assert.Throws<ArgumentNullException>(() => new CallLocalFinder(CallingInstructionClassifier.Instance, null!, new LocalOriginTransfer()));
        Assert.Throws<ArgumentNullException>(() => new CallLocalFinder(CallingInstructionClassifier.Instance, new LiveLocalTransfer(), null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, _candidates, Flow()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(LoopBody(), null!, Flow()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(LoopBody(), _candidates, null!));
    }

    private static CallLocalFinder Finder(ICallingInstructionClassifier calls) =>
        new(calls, new LiveLocalTransfer(), new LocalOriginTransfer());

    private sealed class CallsAt(params int[] offsets) : ICallingInstructionClassifier
    {
        public bool Calls(CilInstruction instruction) => offsets.Contains(instruction.Offset);
    }

    // Makes locals live where the walk back passes the offset, as loads of them there would.
    private sealed class LiveAt(int offset, params int[] locals) : ILiveLocalTransfer
    {
        public void Transfer(CilInstruction instruction, ImmutableHashSet<int> candidates, HashSet<int> live)
        {
            if (instruction.Offset == offset) live.UnionWith(locals);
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
            if (instruction.Offset == 10) origins.Clear();
        }
    }
}
