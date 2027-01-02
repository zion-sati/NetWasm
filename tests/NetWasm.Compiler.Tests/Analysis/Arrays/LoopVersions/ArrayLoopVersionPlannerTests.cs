// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class ArrayLoopVersionPlannerTests
{
    private readonly ValidatedControlFlowGraph _flow = Flow(SpanRead());
    private readonly Fakes _fakes = new();

    private ImmutableArray<ArrayLoopVersion> Plan(params ArrayLoopInduction[] loops)
    {
        _fakes.Loops = [.. loops];
        return new ArrayLoopVersionPlanner(_fakes, _fakes, _fakes, _fakes, _fakes, _fakes, _fakes, _fakes).Plan(_flow);
    }

    [Fact]
    public void PlansNothingForAMethodWithNoCountedLoop()
    {
        Assert.Empty(Plan());
        Assert.Equal(0, _fakes.AddressesRead);
    }

    [Fact]
    public void BuildsAVersionOfALoopWithChecksToProve()
    {
        _fakes.Proved = true;

        var version = Assert.Single(Plan(SpanLoop(_flow)));

        Assert.Same(_fakes.Version, version);
        Assert.Equal([2], _fakes.Entries!.Value);
    }

    // The test ahead of a version pushes as if the stack were empty, and may return.
    [Fact]
    public void PlansNoVersionOfALoopThatStartsWithValuesOnTheStack()
    {
        _fakes.Proved = true;

        Assert.Empty(Plan(SpanLoop(_flow) with { StartsOnEmptyStack = false }));
    }

    // The index, a local the loop stores and one whose address is taken may change; any other stays put.
    [Fact]
    public void TellsTheScannerWhichLocalsTheLoopLeavesAlone()
    {
        _fakes.Proved = true;

        Plan(SpanLoop(_flow));

        Assert.False(_fakes.Changes!.LeavesAlone(Counter));
        Assert.False(_fakes.Changes!.LeavesAlone(At));
        Assert.False(_fakes.Changes!.LeavesAlone(Start));
        Assert.True(_fakes.Changes!.LeavesAlone(Length));
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void PlansNoVersionWithoutAProvedCheckADeadIndexAndAnEntry(bool proved, bool live, bool entered)
    {
        _fakes.Proved = proved;
        _fakes.Live = live;
        _fakes.EntryBranches = entered ? [2] : null;

        Assert.Empty(Plan(SpanLoop(_flow)));
    }

    [Fact]
    public void RequiresItsCollaboratorsAndAGraph()
    {
        var f = _fakes;
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(null!, f, f, f, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(f, null!, f, f, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(f, f, null!, f, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(f, f, f, null!, f, f, f, f));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(f, f, f, f, null!, f, f, f));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(f, f, f, f, f, null!, f, f));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(f, f, f, f, f, f, null!, f));
        Assert.Throws<ArgumentNullException>(() => new ArrayLoopVersionPlanner(f, f, f, f, f, f, f, null!));
        Assert.Throws<ArgumentNullException>(
            () => new ArrayLoopVersionPlanner(f, f, f, f, f, f, f, f).Plan(null!));
    }

    private sealed class Fakes : IArrayLoopInductionAnalyzer, IAddressTakenLocalFinder, ILoopStoreCounter, IDerivedSumReader,
        ILoopCheckScanner, IIndexLivenessChecker, ILoopEntryBranchFinder, IArrayLoopVersionBuilder
    {
        public ImmutableArray<ArrayLoopInduction> Loops { get; set; }

        public int AddressesRead { get; private set; }

        public bool Proved { get; set; }

        public bool Live { get; set; }

        public ImmutableArray<int>? EntryBranches { get; set; } = [2];

        public LoopChanges? Changes { get; private set; }

        public ImmutableArray<int>? Entries { get; private set; }

        public ArrayLoopVersion Version { get; } = new(
            new ArrayLoopInduction(0, -1, 0, 0, 0, []), [], [], []);

        public ImmutableArray<ArrayLoopInduction> Analyze(ValidatedControlFlowGraph controlFlow) => Loops;

        public IReadOnlySet<int> Find(CilMethodBody body)
        {
            AddressesRead++;
            return new HashSet<int> { Start };
        }

        public IReadOnlyDictionary<int, int> Count(ControlFlowGraph graph, ArrayLoopInduction loop) =>
            new Dictionary<int, int> { [At] = 1 };

        public DerivedSums Read(
            ValidatedControlFlowGraph controlFlow, ArrayLoopInduction loop, IReadOnlyDictionary<int, int> stores) =>
            new(-1, new Dictionary<int, ValueOrigin>());

        public LoopCheckSet Scan(
            ValidatedControlFlowGraph controlFlow, ArrayLoopInduction loop, LoopChanges changes, DerivedSums derived)
        {
            Changes = changes;
            var checks = new LoopCheckSet();
            if (Proved) checks.Checks.Add(LoopVersionFixtures.Check);
            return checks;
        }

        public bool Check(ControlFlowGraph graph, ArrayLoopInduction loop) => Live;

        public ImmutableArray<int>? Find(ControlFlowGraph graph, ArrayLoopInduction loop) => EntryBranches;

        public ArrayLoopVersion Build(
            ValidatedControlFlowGraph controlFlow,
            ArrayLoopInduction loop,
            LoopCheckSet checks,
            ImmutableArray<int> entries,
            LoopChanges changes)
        {
            Entries = entries;
            return Version;
        }
    }
}
