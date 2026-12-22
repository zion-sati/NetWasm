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

public sealed class LoopCheckScannerTests
{
    private readonly FakeAligner _aligner = new();
    private readonly FakeCollector _collector = new();
    private readonly LoopChanges _changes = Changes();

    private LoopCheckSet Scan(DerivedSums derived, out ValidatedControlFlowGraph flow)
    {
        flow = Flow(SpanRead());
        return new LoopCheckScanner(_aligner, _collector, new ValueOriginTracker()).Scan(flow, SpanLoop(flow), _changes, derived);
    }

    [Fact]
    public void GivesEachInstructionOfTheBodyToTheCollector()
    {
        var checks = Scan(new DerivedSums(-1, new Dictionary<int, ValueOrigin>()), out var flow);

        // Every instruction of the body's blocks up to the increment, the guard's block left out.
        Assert.Equal([Body, Body + 1, Body + 2, Body + 3, Check], _collector.Asked.Select(asked => asked.Offset).Order());
        Assert.All(_collector.Asked, asked => Assert.Equal(BlockAt(flow, Body), asked.Block));
        Assert.All(_collector.Asked, asked => Assert.Same(_changes, asked.Changes));
        Assert.Same(_collector.Set, checks);
    }

    // The first block computes the sums, so it starts without them.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void SeedsEveryBlockButTheFirstWithTheSums(bool first, int seeded)
    {
        var flow = Flow(SpanRead());
        Dictionary<int, ValueOrigin> sums = new() { [At] = Sum(Start, Counter) };

        Scan(new DerivedSums(first ? BlockAt(flow, Body) : -1, sums), out _);

        Assert.All(_aligner.Seeds, count => Assert.Equal(seeded, count));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new LoopCheckScanner(null!, _collector, new ValueOriginTracker()));
        Assert.Throws<ArgumentNullException>(() => new LoopCheckScanner(_aligner, null!, new ValueOriginTracker()));
        Assert.Throws<ArgumentNullException>(() => new LoopCheckScanner(_aligner, _collector, null!));
    }

    private sealed class FakeAligner : IOriginStackAligner
    {
        public List<int> Seeds { get; } = [];

        public void Align(
            List<ValueOrigin> origins,
            Dictionary<int, ValueOrigin> copies,
            IReadOnlyDictionary<int, ValueOrigin> seed,
            ImmutableArray<CliValueKind> stack)
        {
            Seeds.Add(seed.Count);
            origins.Clear();
            origins.AddRange(Enumerable.Repeat(ValueOrigin.Unknown, stack.Length));
        }
    }

    private sealed class FakeCollector : ILoopCheckCollector
    {
        public List<(int Offset, int Block, LoopChanges Changes)> Asked { get; } = [];

        public LoopCheckSet? Set { get; private set; }

        public bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks)
        {
            Asked.Add((candidate.Instruction.Offset, candidate.Block, candidate.Changes));
            Set = checks;
            return false;
        }
    }
}
