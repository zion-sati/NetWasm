// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

using static SwitchDecidedBodies;

// A body is read past the branches its feature switches decide: the code a decided branch skips is dropped unless a
// branch from outside it lands in it. Anything else is read as written.
public sealed class SwitchDecidedBranchPrunerTests
{
    // The finder decides at the instructions it is given, going on at the index it names; the checker says whether a
    // branch from outside the range lands in it.
    [Fact]
    public void ADecidedRangeThatNothingLandsInIsDropped()
    {
        var body = Body(Load(0), Load(1), Load(2), Load(3), Load(4), Return());
        var decided = new Decisions(new() { [1] = 4 });

        var pruned = Pruner(decided, new Entries([])).Prune(body);

        Assert.Equal([0, 4, 5], pruned.Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void ADecidedRangeSomethingLandsInIsKept()
    {
        var body = Body(Load(0), Load(1), Load(2), Load(3), Load(4), Return());
        var decided = new Decisions(new() { [1] = 4 });
        var entries = new Entries([(1, 4)]);

        var pruned = Pruner(decided, entries).Prune(body);

        Assert.Same(body, pruned);
        Assert.Equal([(1, 4)], entries.Asked);
    }

    // Each instruction is asked once, and a dropped range is not asked again from inside it.
    [Fact]
    public void EachInstructionOutsideADroppedRangeIsAskedOnce()
    {
        var body = Body(Load(0), Load(1), Load(2), Load(3), Load(4), Return());
        var decided = new Decisions(new() { [1] = 4 });

        Pruner(decided, new Entries([])).Prune(body);

        Assert.Equal([0, 1, 4, 5], decided.Asked);
    }

    [Fact]
    public void TheFinderIsGivenTheIndexOfEveryInstructionByItsOffset()
    {
        var body = Body(Load(0), Load(1), Return());
        var decided = new Decisions([]);
        var landings = new Landings();

        Pruner(decided, new Entries([]), landings).Prune(body);

        Assert.Equal(new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2 }, decided.Indices);
        Assert.Equal(new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2 }, landings.Indices);
    }

    [Fact]
    public void ABodyWithExceptionRegionsIsReadAsWrittenWithoutAskingAnyone()
    {
        var body = Body(Load(0), Load(1), Load(2), Return()) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)],
        };
        var decided = new Decisions(new() { [1] = 3 });

        Assert.Same(body, Pruner(decided, new Entries([])).Prune(body));
        Assert.Empty(decided.Asked);
    }

    // With the real finder and reader: the pruner as the compiler composes it.
    // Offsets are indices. The call at 0 answers the switch; the branch at 2, past a nop, jumps to 5.
    [Theory]
    [InlineData(true, CilOperation.BranchIfTrue, new[] { 5, 6 })]
    [InlineData(false, CilOperation.BranchIfFalse, new[] { 5, 6 })]
    [InlineData(false, CilOperation.BranchIfTrue, new[] { 3, 4, 5, 6 })]
    [InlineData(true, CilOperation.BranchIfFalse, new[] { 3, 4, 5, 6 })]
    public void ADecidedBranchKeepsOnlyTheCodeItReaches(bool value, CilOperation branch, int[] kept)
    {
        var body = Body(Call(), Nop(), Branch(branch, 5), Load(1), Return(), Load(2), Return());

        var pruned = Composed(value).Prune(body);

        Assert.Equal(kept, pruned.Instructions.Select(static instruction => instruction.Offset));
    }

    public static TheoryData<string, CilInstruction[]> Landed => new()
    {
        // The call at 2 would drop 2 to 5, but the branch at 1 lands at 4.
        { "a landing from before", [Load(1), Branch(CilOperation.BranchIfFalse, 4), Call(), Branch(CilOperation.BranchIfTrue, 6),
            Load(2), Return(), Load(3), Return()] },
        // The call at 0 would drop 0 to 3, but the branch at 5 lands at 1.
        { "a landing from after", [Call(), Nop(), Branch(CilOperation.BranchIfTrue, 4), Return(), Load(1), Branch(CilOperation.Branch, 1)] },
    };

    [Theory]
    [MemberData(nameof(Landed))]
    public void ALandingFromOutsideKeepsTheRange(string shape, CilInstruction[] instructions)
    {
        var body = Body(instructions);

        Assert.True(ReferenceEquals(body, Composed(true).Prune(body)), shape);
    }

    // A branch inside the dropped range that lands inside it goes with it.
    [Fact]
    public void ALandingFromInsideTheRangeGoesWithIt()
    {
        var body = Body(Call(), Branch(CilOperation.BranchIfTrue, 5), Load(1), Branch(CilOperation.BranchIfFalse, 4), Nop(),
            Load(2), Return());

        Assert.Equal([5, 6], Composed(true).Prune(body).Instructions.Select(static instruction => instruction.Offset));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new SwitchDecidedBranchPruner(null!, new Entries([]), new Decisions([])));
        Assert.Throws<ArgumentNullException>(() => new SwitchDecidedBranchPruner(new Landings(), null!, new Decisions([])));
        Assert.Throws<ArgumentNullException>(() => new SwitchDecidedBranchPruner(new Landings(), new Entries([]), null!));
        Assert.Throws<ArgumentNullException>(() => Pruner(new Decisions([]), new Entries([])).Prune(null!));
    }

    private static SwitchDecidedBranchPruner Pruner(
        IDecidedBranchFinder decided, IRangeEntryChecker entries, IBranchLandingReader? landings = null) =>
        new(landings ?? new Landings(), entries, decided);

    private static SwitchDecidedBranchPruner Composed(bool value) =>
        new(new BranchLandingReader(), new RangeEntryChecker(), new DecidedBranchFinder(new Calls(), new Values(value)));

    // Decides by index: the instruction at a key goes on at its value.
    private sealed class Decisions(Dictionary<int, int> ends) : IDecidedBranchFinder
    {
        public List<int> Asked { get; } = [];

        public IReadOnlyDictionary<int, int>? Indices { get; private set; }

        public int? Find(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int index)
        {
            Asked.Add(index);
            Indices = indices;
            return ends.TryGetValue(index, out var end) ? end : null;
        }
    }

    // Reads no landings, whatever the body, and notes the indices it is given.
    private sealed class Landings : IBranchLandingReader
    {
        public IReadOnlyDictionary<int, int>? Indices { get; private set; }

        public BranchLandings Read(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices)
        {
            Indices = indices;
            return new BranchLandings(new Dictionary<int, ImmutableArray<int>>());
        }
    }

    // Reports the given ranges as entered from outside, and notes each range it is asked about.
    private sealed class Entries((int Start, int End)[] entered) : IRangeEntryChecker
    {
        public List<(int Start, int End)> Asked { get; } = [];

        public bool IsEnteredFromOutside(BranchLandings landings, int start, int end)
        {
            Asked.Add((start, end));
            return entered.Contains((start, end));
        }
    }
}
