// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// The solution follows control flow: what is known of a stack slot at an instruction is what every path to it says. The
// successors and what each instruction does to the slots are scripted.
public sealed class ExactArrayStateSolverTests
{
    private static readonly StackSlot Known = new(StringType);
    private readonly Successors _successors = new();
    private readonly Transfers _transfers = new();
    private readonly ImmutableArray<CliTypeIdentity> _locals = [Of(StringType)];

    [Fact]
    public void FollowsAnInstructionsEffectOntoTheOneAfterIt()
    {
        var instructions = Nops(3);
        _successors.Edges[0] = [1];
        _successors.Edges[1] = [2];
        _transfers.After[0] = [Known];
        _transfers.After[1] = [Known, default];

        var states = Solve(instructions, Stacks((0, 0), (1, 1), (2, 2)));

        Assert.Equal([[], [Known], [Known, default]], states.Select(static state => state?.ToArray()));
        Assert.Equal([(0, 1), (1, 2)], _transfers.Calls.Select(static call => (call.Offset, call.After)));
        Assert.Equal([0, 1], _transfers.Calls.Select(static call => call.Before.Length));
    }

    [Fact]
    public void AnInstructionNoPathReachesHasNoState()
    {
        var instructions = Nops(3);
        _successors.Edges[0] = [2];
        _transfers.After[0] = [];

        var states = Solve(instructions, Stacks((0, 0), (1, 0), (2, 0)));

        Assert.Null(states[1]);
        Assert.NotNull(states[2]);
    }

    [Fact]
    public void ThePassToTheOffsetsIndicesAndTheCountIsTheSameEveryTime()
    {
        var instructions = ImmutableArray.Create(At(10, CilOperation.Nop), At(20, CilOperation.Nop), At(30, CilOperation.Nop));
        _successors.Edges[0] = [1];
        _successors.Edges[1] = [2];
        _transfers.After[10] = [];
        _transfers.After[20] = [];

        Solve(instructions, Stacks((10, 0), (20, 0), (30, 0)));

        Assert.Equal(new Dictionary<int, int> { [10] = 0, [20] = 1, [30] = 2 }, _successors.Indexes);
        Assert.Equal(3, _successors.Count);
        Assert.Single(_transfers.Caches.Distinct());
        Assert.Equal([10, 20], _transfers.Calls.Select(static call => call.Offset));
    }

    [Fact]
    public void AnInstructionWithNoSuccessorEndsTheWalk()
    {
        var states = Solve(Nops(1), Stacks((0, 0)));

        Assert.Empty(_transfers.Calls);
        Assert.Equal([[]], states.Select(static state => state?.ToArray()));
    }

    [Fact]
    public void ANextInstructionWithNoStackEndsTheWalk()
    {
        var instructions = Nops(2);
        _successors.Edges[0] = [1];

        var states = Solve(instructions, Stacks((0, 0)));

        Assert.Empty(_transfers.Calls);
        Assert.Null(states[1]);
    }

    [Fact]
    public void ASuccessorWithNoStackOrAnotherDepthIsSkipped()
    {
        var instructions = Nops(4);
        _successors.Edges[0] = [1, 2, 3];
        _transfers.After[0] = [Known];

        // Instruction 1 is one deep, 2 is three deep, and 3 has none recorded.
        var states = Solve(instructions, Stacks((0, 0), (1, 1), (2, 3)));

        Assert.Equal([Known], states[1]!);
        Assert.Null(states[2]);
        Assert.Null(states[3]);
    }

    // The path through 2 is walked first, as the last one pushed.
    [Fact]
    public void AMeetingPathThatLosesASlotClearsItAndWalksOnAgain()
    {
        var instructions = Nops(4);
        _successors.Edges[0] = [1, 2];
        _successors.Edges[1] = [3];
        _successors.Edges[2] = [3];
        _transfers.After[0] = [Known, Known];
        _transfers.After[1] = [Known, default];
        _transfers.After[2] = [Known, Known];

        var states = Solve(instructions, Stacks((0, 0), (1, 2), (2, 2), (3, 2)));

        Assert.Equal([Known, default], states[3]!);
        Assert.Equal(2, _successors.Found.Count(static index => index == 3));
    }

    [Fact]
    public void AMeetingPathThatAddsNothingChangesNothing()
    {
        var instructions = Nops(4);
        _successors.Edges[0] = [1, 2];
        _successors.Edges[1] = [3];
        _successors.Edges[2] = [3];
        _transfers.After[0] = [Known, Known];
        _transfers.After[1] = [Known, Known];
        _transfers.After[2] = [Known, default];

        var states = Solve(instructions, Stacks((0, 0), (1, 2), (2, 2), (3, 2)));

        Assert.Equal([Known, default], states[3]!);
        Assert.Equal(1, _successors.Found.Count(static index => index == 3));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var solver = Solver();
        var instructions = Nops(1);

        Assert.Throws<ArgumentNullException>(() => new ExactArrayStateSolver(null!, _transfers));
        Assert.Throws<ArgumentNullException>(() => new ExactArrayStateSolver(_successors, null!));
        Assert.Throws<ArgumentNullException>(() => solver.Solve(instructions, null!, _locals, Arguments));
        Assert.Throws<ArgumentNullException>(() => solver.Solve(instructions, Stacks((0, 0)), _locals, null!));
    }

    private static ImmutableArray<CilInstruction> Nops(int count) =>
        [.. Enumerable.Range(0, count).Select(static index => At(index, CilOperation.Nop))];

    private static CliTypeIdentity Arguments(int index) => Of(ObjectType);

    private ExactArrayStateSolver Solver() => new(_successors, _transfers);

    private StackSlot[]?[] Solve(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> stacks) =>
        Solver().Solve(instructions, stacks, _locals, Arguments);

    private sealed class Successors : IInstructionSuccessorFinder
    {
        public Dictionary<int, int[]> Edges { get; } = [];

        public IReadOnlyDictionary<int, int>? Indexes { get; private set; }

        public int Count { get; private set; }

        public List<int> Found { get; } = [];

        public IReadOnlyList<int> Find(CilInstruction instruction, int index, IReadOnlyDictionary<int, int> indexes, int count)
        {
            Indexes = indexes;
            Count = count;
            Found.Add(index);
            return Edges.TryGetValue(index, out var next) ? next : [];
        }
    }

    private sealed class Transfers : IExactSlotTransfer
    {
        // What each instruction, by offset, leaves.
        public Dictionary<int, StackSlot[]> After { get; } = [];

        public List<(int Offset, StackSlot[] Before, int After)> Calls { get; } = [];

        public List<Dictionary<CliTypeIdentity, bool>> Caches { get; } = [];

        public void Transfer(
            CilInstruction instruction,
            List<StackSlot> slots,
            int after,
            ImmutableArray<CliTypeIdentity> localSignatureTypes,
            Func<int, CliTypeIdentity> argumentType,
            Dictionary<CliTypeIdentity, bool> soleElements)
        {
            Calls.Add((instruction.Offset, [.. slots], after));
            Caches.Add(soleElements);
            slots.Clear();
            slots.AddRange(After[instruction.Offset]);
        }
    }
}
