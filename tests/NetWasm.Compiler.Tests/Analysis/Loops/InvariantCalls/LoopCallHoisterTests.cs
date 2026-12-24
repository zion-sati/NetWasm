// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class LoopCallHoisterTests
{
    private sealed class FixedWrittenSlots(params (bool Argument, int Index)[] slots) : IWrittenSlotFinder
    {
        public List<(int Start, int End)> Asked { get; } = [];

        public HashSet<(bool Argument, int Index)> Find(ImmutableArray<CilInstruction> instructions, int start, int end)
        {
            Asked.Add((start, end));
            return [.. slots];
        }
    }

    private sealed class RecordingFinder(ImmutableArray<MovableCall> movable) : IMovableCallFinder
    {
        public List<(int Jump, int End, (bool Argument, int Index)[] Written)> Asked { get; } = [];

        public ImmutableArray<MovableCall> Find(CallHoistingState state, int jump, int end, HashSet<(bool Argument, int Index)> written)
        {
            Asked.Add((jump, end, [.. written.Order()]));
            return movable;
        }
    }

    private sealed class ReversingSelector : IOutermostCallSelector
    {
        public ImmutableArray<MovableCall> Select(ImmutableArray<MovableCall> movable) => [.. movable.Reverse()];
    }

    private sealed class RecordingMover : ICallMover
    {
        public List<(int Jump, MovableCall[] Moved)> Moves { get; } = [];

        public void Move(CallHoistingState state, int jump, ImmutableArray<MovableCall> moved) => Moves.Add((jump, [.. moved]));
    }

    [Fact]
    public void MovesTheOutermostOfTheLoopsMovableCallsAheadOfItsJump()
    {
        var movable = ImmutableArray.Create(new MovableCall(1, 2, Sqrt), new MovableCall(3, 4, Pow));
        var written = new FixedWrittenSlots((false, 1));
        var finder = new RecordingFinder(movable);
        var mover = new RecordingMover();
        var state = State([Arg(0), Arg(1), Call(Sqrt), Arg(1), Call(Pow), I(CilOperation.Pop)]);

        new LoopCallHoister(written, finder, new ReversingSelector(), mover).Hoist(state, 0, 5);

        Assert.Equal([(1, 5)], written.Asked);
        Assert.Equal([(0, 5)], finder.Asked.Select(static ask => (ask.Jump, ask.End)));
        Assert.Equal(0, Assert.Single(mover.Moves).Jump);
        Assert.Equal([movable[1], movable[0]], mover.Moves[0].Moved);
    }

    [Fact]
    public void ASlotWhoseAddressTheMethodTakesCountsAsWrittenInEveryLoop()
    {
        var finder = new RecordingFinder([]);
        var state = State([Arg(0), I(CilOperation.LoadLocalAddress, new CilOperand.Index(1)), Call(Sqrt)]);

        new LoopCallHoister(new FixedWrittenSlots((true, 0)), finder, new ReversingSelector(), new RecordingMover()).Hoist(state, 0, 2);

        Assert.Equal([[(false, 1), (true, 0)]], finder.Asked.Select(static ask => ask.Written));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var finder = new RecordingFinder([]);
        Assert.Throws<ArgumentNullException>(() => new LoopCallHoister(null!, finder, new ReversingSelector(), new RecordingMover()));
        Assert.Throws<ArgumentNullException>(() => new LoopCallHoister(new FixedWrittenSlots(), null!, new ReversingSelector(), new RecordingMover()));
        Assert.Throws<ArgumentNullException>(() => new LoopCallHoister(new FixedWrittenSlots(), finder, null!, new RecordingMover()));
        Assert.Throws<ArgumentNullException>(() => new LoopCallHoister(new FixedWrittenSlots(), finder, new ReversingSelector(), null!));
    }
}
