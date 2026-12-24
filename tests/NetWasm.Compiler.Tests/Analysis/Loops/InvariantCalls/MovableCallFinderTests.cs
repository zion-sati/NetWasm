// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class MovableCallFinderTests
{
    private sealed class PureAt(params int[] calls) : IPureCallResolver
    {
        public List<int> Asked { get; } = [];

        public MethodInstanceModel? Resolve(CilInstruction instruction)
        {
            Asked.Add(instruction.Offset);
            return calls.Contains(instruction.Offset) ? (instruction.Offset % 2 == 0 ? Pow : Sqrt) : null;
        }
    }

    private sealed class Windows(Dictionary<int, int?> byCall) : ICallWindowFinder
    {
        public List<(int Start, int Call, int Count, string Seen)> Asked { get; } = [];

        public int? Find(CallHoistingState state, int start, int call, int count, HashSet<(bool Argument, int Index)> written,
            Dictionary<int, int?> windows)
        {
            Asked.Add((start, call, count, string.Join(",", windows.Keys.Order())));
            return byCall[call];
        }
    }

    private static readonly HashSet<(bool Argument, int Index)> Written = [];
    private static readonly CilInstruction[] Code = [.. Enumerable.Repeat(I(CilOperation.Pop), 10)];

    [Fact]
    public void EachPureCallWithAWindowIsMovableInTheOrderOfTheCalls()
    {
        var windows = new Windows(new() { [3] = 2, [4] = null, [6] = 5 });

        var movable = new MovableCallFinder(new PureAt(3, 4, 6), windows).Find(State(Code), 1, 8, Written);

        Assert.Equal([new(2, 3, Sqrt), new(5, 6, Pow)], movable);
        // The window of each call is asked from the loop's first instruction, with the windows found before it.
        Assert.Equal([(2, 3, 1, ""), (2, 4, 2, "3"), (2, 6, 2, "3,4")], windows.Asked);
    }

    [Fact]
    public void AClaimedCallIsNotLookedAt()
    {
        var pure = new PureAt(3);
        var windows = new Windows(new() { [3] = 2 });
        var state = State(Code);
        state.Claimed.Add(3);

        Assert.Empty(new MovableCallFinder(pure, windows).Find(state, 1, 8, Written));
        Assert.DoesNotContain(3, pure.Asked);
        Assert.Empty(windows.Asked);
    }

    [Fact]
    public void ACallWhoseWindowAnotherBranchLandsInsideIsNotMovableButIsRemembered()
    {
        var windows = new Windows(new() { [3] = 2, [5] = 4 });
        // A branch lands on the instruction at 3, inside the window of the call at 3, which starts at 2.
        var landed = new int[11];
        for (var index = 4; index < 11; index++) landed[index] = 1;

        var movable = new MovableCallFinder(new PureAt(3, 5), windows).Find(State(Code, landed), 1, 8, Written);

        Assert.Equal([new(4, 5, Sqrt)], movable);
        Assert.Equal("3", windows.Asked[1].Seen);
    }

    [Fact]
    public void OnlyTheCallsBetweenTheEntryJumpAndTheTestAreLookedAt()
    {
        var pure = new PureAt(0, 1, 2, 8, 9);
        var windows = new Windows(new() { [2] = 1 });

        var movable = new MovableCallFinder(pure, windows).Find(State(Code), 1, 3, Written);

        Assert.Equal([new MovableCall(1, 2, Pow)], movable);
        Assert.Equal([2], pure.Asked);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new MovableCallFinder(null!, new Windows([])));
        Assert.Throws<ArgumentNullException>(() => new MovableCallFinder(new PureAt(), null!));
    }
}
