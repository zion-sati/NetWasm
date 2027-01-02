// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.CheckedSpans;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Tests.Analysis.Loops.CheckedSpans;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks;

public sealed class MovedLoopPlannerTests
{
    private const int Builder = 0;
    private const int Element = 1;
    private const int Room = 2;
    private const int Used = 3;
    private const int Counter = 4;

    [Fact]
    public void ALoopThatARareBlockGoesBackToIsPlanned()
    {
        var body = Moved();

        var loop = Assert.Single(Plan(body));

        Assert.Equal(CilOperation.Branch, body.Instructions[loop.Head - 1].Operation);
        Assert.Equal(CilOperation.BranchIfLessThanSigned, body.Instructions[loop.Back].Operation);
        Assert.Equal(Counter, ((CilOperand.Index)body.Instructions[loop.Condition].Operand).Value);
        Assert.Empty(loop.Entries);
        Assert.Empty(loop.Slots);
        Assert.False(loop.Nested);
        Assert.Equal(ByRefFixtures.AddNative, ((CilOperand.MethodInstance)body.Instructions[Assert.Single(loop.Ranges!.Marks).Key].Operand).Value);
    }

    [Fact]
    public void ALoopThatNothingGoesBackToIsNot() => Assert.Empty(Plan(Moved(back: "out")));

    [Fact]
    public void ALoopThatNothingIsLoadedAheadOfIsNot() => Assert.Empty(Plan(Moved(ahead: static code => code.Op(CilOperation.Nop))));

    // A loop around this one goes back there on every iteration.
    [Fact]
    public void ALoopThatOnlyCodeAheadOfItGoesBackToIsNot() => Assert.Empty(Plan(Method(static code => Tested(Ahead(code.Argument(0)
        .Branch(CilOperation.BranchIfTrue, "again").Op(CilOperation.Nop).Label("again"))).Label("rare").Label("out").Int(0).Return())));

    [Fact]
    public void ALoopThatHoldsAnotherIsNot() => Assert.Empty(Plan(Moved(body: static code => Adds(code.Loop(5, static inner => inner.Op(CilOperation.Nop))))));

    [Fact]
    public void ALoopTooLongToCopyIsNot() => Assert.Empty(Plan(Moved(), copyBudget: 5));

    [Fact]
    public void ALoopThatAddsNothingIsNot() => Assert.Empty(Plan(Moved(body: static code => code.Op(CilOperation.Nop))));

    // The loop that was moved stays, for a span over nothing, and both leave their rare block to the one behind them.
    [Fact]
    public void TheMovedLoopGetsACopyBehindATestThatTheRareBlockGoesBackTo()
    {
        var body = Method(static code => Tested(Ahead(code), static code => Adds(code).Branch(CilOperation.Branch, "over")
            .Label("rare").Of(Builder).Call(Grower), Ahead).Int(0).Return());

        var moved = RareBlockKit.Outliner().Rewrite(body);

        Stacks.Validate(Graphs.Build(moved));
        var code = moved.Instructions;
        var calls = code.Where(static instruction => instruction.Operand is CilOperand.MethodInstance).Select(static instruction => ((CilOperand.MethodInstance)instruction.Operand).Value).ToArray();
        Assert.Equal([ByRefFixtures.AddNative, ByRefFixtures.NonZero, ByRefFixtures.AddNative, Grower], calls);
        // Both loops branch to the one rare block, which goes back to the loads, ahead of the test.
        var grows = Enumerable.Range(0, code.Length).Single(index => code[index].Operand is CilOperand.MethodInstance { Value: var called } && called == Grower) - 1;
        Assert.Equal(2, code.Count(instruction => instruction.Operation == CilOperation.BranchIfGreaterThanOrEqualUnsigned &&
            instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target == grows));
        Assert.Contains(code[grows..], static instruction => instruction is
        { Operation: CilOperation.BranchIfLessThanSigned, Operand: CilOperand.BranchTarget { Offset: 0 } });
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var layouts = new MethodBranchLayoutReader(new NonFallthroughEntryFinder());
        var loops = new JumpEnteredLoopFinder();
        var loads = new LocalFieldLoadReader(CilOperation.LoadLocalAddress);
        var accesses = CheckedSpanKit.Finder();
        var tests = new SpanAddressTestWriter(new ByRefFixtures.Methods());

        Assert.Throws<ArgumentNullException>(() => new MovedLoopPlanner(layouts, loops, loads, accesses, tests, 100).Plan(null!));
        Assert.Throws<ArgumentNullException>(() => { _ = new MovedLoopPlanner(null!, loops, loads, accesses, tests, 100); });
        Assert.Throws<ArgumentNullException>(() => { _ = new MovedLoopPlanner(layouts, null!, loads, accesses, tests, 100); });
        Assert.Throws<ArgumentNullException>(() => { _ = new MovedLoopPlanner(layouts, loops, null!, accesses, tests, 100); });
        Assert.Throws<ArgumentNullException>(() => { _ = new MovedLoopPlanner(layouts, loops, loads, null!, tests, 100); });
        Assert.Throws<ArgumentNullException>(() => { _ = new MovedLoopPlanner(layouts, loops, loads, accesses, null!, 100); });
    }

    private static System.Collections.Immutable.ImmutableArray<InvariantSlotLoop> Plan(CilMethodBody body, int copyBudget = 100) =>
        new MovedLoopPlanner(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new JumpEnteredLoopFinder(), new LocalFieldLoadReader(CilOperation.LoadLocalAddress),
            CheckedSpanKit.Finder(), new SpanAddressTestWriter(new ByRefFixtures.Methods()), copyBudget).Plan(Stacks.Validate(Graphs.Build(body)));

    // again: ahead; loop { body; step; test } return; rare: grow; goto again;
    private static CilMethodBody Moved(string back = "again", Func<CilBuilder, CilBuilder>? ahead = null, Func<CilBuilder, CilBuilder>? body = null) =>
        Method(code => Tested((ahead ?? Ahead)(code.Label("again")), body ?? Adds).Label("out").Int(0).Return()
            .Label("rare").Of(Builder).Call(Grower).Branch(CilOperation.Branch, back));

    private static CilBuilder Tested(CilBuilder code, Func<CilBuilder, CilBuilder>? body = null, Func<CilBuilder, CilBuilder>? last = null) =>
        (last ?? (static code => code))((body ?? Adds)(code.Branch(CilOperation.Branch, "test").Label("start"))).Label("over").Get(Counter).Int(1)
            .Op(CilOperation.Add).Set(Counter).Label("test").Get(Counter).Int(10).Branch(CilOperation.BranchIfLessThanSigned, "start");

    private static CilBuilder Ahead(CilBuilder code) => code.Of(Builder).Inner(Values).Read(First).Set(Element)
        .Of(Builder).Inner(Values).Read(Extent).Set(Room).Of(Builder).Read(Count).Set(Used);

    // The element, where there is room, and one more used.
    private static CilBuilder Adds(CilBuilder code) => code.Get(Used).Get(Room).Branch(CilOperation.BranchIfGreaterThanOrEqualUnsigned, "rare")
        .Get(Element).Get(Used).Op(CilOperation.ConvertNativeUInt).Call(ByRefFixtures.AddNative).Drop()
        .Get(Used).Int(1).Op(CilOperation.Add).Set(Used);

    private static CilMethodBody Method(Func<CilBuilder, CilBuilder> write)
    {
        var body = Body(write);
        var (address, whole) = (ByRefFixtures.Reference, ByRefFixtures.Integer);
        return body with
        {
            Locals = [CliValueKind.ValueType, CliValueKind.ManagedAddress, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4],
            LocalSignatureTypes = [body.LocalSignatureTypes[0], address, whole, whole, whole, whole],
        };
    }
}
