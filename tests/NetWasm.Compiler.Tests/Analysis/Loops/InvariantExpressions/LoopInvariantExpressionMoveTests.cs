// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantExpressions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions.ExpressionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantExpressions;

// Which starts of which loops the hoister asks for, and what it does with what is read there.
public sealed class LoopInvariantExpressionMoveTests
{
    // 0 nop (the entry jump), 1 to 6 the loop, its test's branch at 4.
    private static readonly ImmutableArray<CilInstruction> Code = Numbered(
        Jump(CilOperation.Branch, 5), I(CilOperation.Nop), I(CilOperation.Nop), I(CilOperation.Nop),
        Jump(CilOperation.BranchIfTrue, 6), I(CilOperation.Nop), Jump(CilOperation.BranchIfTrue, 1), I(CilOperation.Return));

    [Theory]
    [InlineData(CliValueKind.I4, "primitive:i4")]
    [InlineData(CliValueKind.I8, "primitive:i8")]
    [InlineData(CliValueKind.F4, "primitive:f4")]
    [InlineData(CliValueKind.F8, "primitive:f8")]
    public void KeepsEachValueInANewLocalAheadOfTheEntryJump(CliValueKind kind, string type)
    {
        var body = Body(Code) with { MaxStack = 2, LocalSignatureTypes = [.. Enumerable.Repeat(Integer, 6)] };
        var reader = new Reader((first, _) => first == 1 ? new(4, kind, 3) : null);
        var mover = new Mover();

        var moved = Hoister(reader, mover).Rewrite(body);

        Assert.Equal([(1, 4, 6)], mover.Moves);
        Assert.Equal(kind, moved.Locals[6]);
        Assert.Equal(type, moved.LocalSignatureTypes[6].CanonicalName);
        Assert.Equal(5, moved.MaxStack);
        // What the mover appended runs ahead of the jump.
        Assert.Equal([CilOperation.Break, CilOperation.Branch], moved.Instructions.Take(2).Select(static instruction => instruction.Operation));
        // The run is claimed: no other start in it is read.
        Assert.Equal([1], reader.Starts.Where(static start => start < 4));
    }

    [Fact]
    public void ReadsNoRunPastItsBoundNorOneARarePathOnlyNeeds()
    {
        var reader = new Reader((_, _) => null);
        Hoister(reader, new Mover(), skippable: [false, true, false, false, false]).Rewrite(Body(Code));

        // Instruction 2 is skippable; 5 and 6 have no forward branch before the loop's end.
        Assert.Equal([1, 3, 4], reader.Starts);
        Assert.All(reader.Limits, static limit => Assert.Equal(6, limit));
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("no jump")]
    [InlineData("no loop")]
    [InlineData("nothing read")]
    public void LeavesABodyWithNothingToMove(string shape)
    {
        var body = Body(shape == "no jump" ? Numbered(I(CilOperation.Return)) : Code);
        var reader = new Reader((_, _) => null);

        var moved = Hoister(reader, new Mover(), enabled: shape != "disabled", loops: shape == "no loop" ? [] : null).Rewrite(body);

        Assert.Same(body, moved);
        Assert.Equal(shape == "nothing read", reader.Starts.Count > 0);
    }

    [Fact]
    public void RequiresItsCollaboratorsAndBody()
    {
        var (layouts, loops, handlers, skip, written) = (new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new Loops([]), new HandlerInstructionFinder(),
            new Skippable(null), new WrittenSlotFinder());
        var (reader, mover) = (new Reader((_, _) => null), new Mover());
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(null!, loops, handlers, skip, written, reader, mover, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(layouts, null!, handlers, skip, written, reader, mover, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(layouts, loops, null!, skip, written, reader, mover, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(layouts, loops, handlers, null!, written, reader, mover, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(layouts, loops, handlers, skip, null!, reader, mover, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(layouts, loops, handlers, skip, written, null!, mover, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(layouts, loops, handlers, skip, written, reader, null!, new AddressTakenVariableFinder(), true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantExpressionHoister(layouts, loops, handlers, skip, written, reader, mover, null!, true));
        Assert.Throws<ArgumentNullException>(() => Hoister(reader, mover).Rewrite(null!));
    }

    private static LoopInvariantExpressionHoister Hoister(
        Reader reader, Mover mover, bool enabled = true, RoslynLoop[]? loops = null, bool[]? skippable = null) =>
        new(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new Loops(loops ?? [new(0, 5, 6)]), new HandlerInstructionFinder(), new Skippable(skippable),
            new WrittenSlotFinder(), reader, mover, new AddressTakenVariableFinder(), enabled);

    private sealed class Loops(RoslynLoop[] loops) : IRoslynLoopFinder
    {
        public IReadOnlyList<RoslynLoop> Find(MethodBranchLayout layout) => loops;
    }

    private sealed class Skippable(bool[]? rare) : ISkippableLoopInstructionFinder
    {
        public bool[] Find(MethodBranchLayout layout, bool[] handlers, RoslynLoop loop) => rare ?? new bool[loop.End - loop.Jump - 1];
    }

    private sealed class Reader(Func<int, int, InvariantExpression?> read) : IInvariantExpressionReader
    {
        public List<int> Starts { get; } = [];
        public List<int> Limits { get; } = [];

        public InvariantExpression? Read(InvariantExpressionScope scope, int first, int limit)
        {
            Starts.Add(first);
            Limits.Add(limit);
            return read(first, limit);
        }
    }

    private sealed class Mover : IInvariantExpressionMover
    {
        public List<(int First, int Last, int Local)> Moves { get; } = [];

        public void Move(
            List<CilInstruction> prefix, List<CilInstruction>[] replacements, ImmutableArray<CilInstruction> instructions,
            int[] targets, int first, int last, int local)
        {
            Moves.Add((first, last, local));
            prefix.Add(I(CilOperation.Break));
        }
    }
}
