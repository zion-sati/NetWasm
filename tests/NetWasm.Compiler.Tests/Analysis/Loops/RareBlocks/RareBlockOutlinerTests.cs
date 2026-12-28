// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;
using static NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks.RareBlockKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks;

public sealed class RareBlockOutlinerTests
{
    private const string LoadsWide = "LoadLocalAddress:0 LoadField:wide StoreLocal:5";
    private const string LoadsCount = "LoadLocalAddress:0 LoadField:count StoreLocal:2";
    private const string Steps = "LoadLocal:3 LoadInt32 Add StoreLocal:3";
    private const string Grows = "LoadLocalAddress:0 Call";

    [Fact]
    public void TheRareBlockGoesBackToTheLoopThroughTheLoadsAheadOfIt()
    {
        var body = Loop();

        Assert.Equal($"{LoadsWide} {LoadsCount} Branch>15 LoadLocal:2 LoadArgument:0 BranchIfLessThanSigned>11 Branch>19 {Steps} " +
            $"LoadLocal:3 LoadInt32 BranchIfLessThanSigned>7 Branch>31 {Grows} {Steps} LoadLocal:3 LoadInt32 BranchIfLessThanSigned>3 {LoadsCount} " +
            "LoadInt32 Return", Moved(body));
    }

    // What moves, or is copied behind the loop, may throw there, and a stack trace names its own line.
    [Theory]
    [InlineData("the loads only the loop has ahead", 0, 3, 0)]
    [InlineData("the block's loads, ahead of the loop", 3, 3, 12)]
    [InlineData("the call", 19, 2, 10)]
    [InlineData("the step", 21, 4, 15)]
    [InlineData("the test", 25, 3, 19)]
    [InlineData("the block's loads, behind the loop", 28, 3, 12)]
    public void CodeThatMovesReportsTheLinesItWasAt(string moved, int place, int length, int from)
    {
        var body = Loop();

        var code = Outliner().Rewrite(body).Instructions.AsSpan(place, length).ToArray();

        Assert.NotEmpty(moved);
        Assert.Equal(body.Instructions.AsSpan(from, length).ToArray().Select(static instruction => (instruction.Operation, instruction.LineOffset)),
            code.Select(static instruction => (instruction.Operation, instruction.LineOffset)));
    }

    [Fact]
    public void ARareBlockThatIsBranchedToGoesBehindTheLoopToo()
    {
        var body = Loop(body: static code => code.Get(2).Argument(0).Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "rare")
            .Op(CilOperation.Nop).Branch(CilOperation.Branch, "over").Label("rare").Grow().LoadCount());

        Assert.Equal($"{LoadsWide} {LoadsCount} Branch>16 LoadLocal:2 LoadArgument:0 BranchIfGreaterThanOrEqualSigned>20 Nop Branch>12 {Steps} " +
            $"LoadLocal:3 LoadInt32 BranchIfLessThanSigned>7 Branch>32 {Grows} {Steps} LoadLocal:3 LoadInt32 BranchIfLessThanSigned>3 {LoadsCount} " +
            "LoadInt32 Return", Moved(body));
    }

    // Nothing reaches the block, so nothing goes on to where it is now.
    [Fact]
    public void ARareBlockBehindTheEndOfAPathIsNotContinuedTo()
    {
        Assert.Contains($"Return {Steps}", Moved(After(static code => code.Int(0).Return())), StringComparison.Ordinal);
        Assert.Contains($"Throw {Steps}", Moved(After(static code => code.Op(CilOperation.LoadNull).Op(CilOperation.Throw))), StringComparison.Ordinal);

        static CilMethodBody After(Func<CilBuilder, CilBuilder> end) => Loop(body: code => end(code.UnlessFull("over")).Grow().LoadCount());
    }

    // Another path goes on through the branch the block ends with, which stays for it.
    [Fact]
    public void ABranchAfterTheRareBlockThatIsBranchedToStays()
    {
        var body = Loop(body: static code => code.UnlessFull("next").Grow().LoadCount().Label("end").Branch(CilOperation.Branch, "over")
            .Label("next").Op(CilOperation.Nop).Branch(CilOperation.Branch, "end"));

        Assert.Equal($"{LoadsWide} {LoadsCount} Branch>18 LoadLocal:2 LoadArgument:0 BranchIfLessThanSigned>12 Branch>22 Branch>14 Nop Branch>11 {Steps} " +
            $"LoadLocal:3 LoadInt32 BranchIfLessThanSigned>7 Branch>34 {Grows} {Steps} LoadLocal:3 LoadInt32 BranchIfLessThanSigned>3 {LoadsCount} " +
            "LoadInt32 Return", Moved(body));
    }

    [Fact]
    public void EachRareBlockGetsAStepAndATestOfItsOwn()
    {
        var body = Loop(body: static code => code.UnlessFull("next").Grow().LoadCount().Branch(CilOperation.Branch, "over")
            .Label("next").UnlessFull("over").Op(CilOperation.Nop).Grow().LoadCount());

        var moved = Moved(body);

        Assert.Equal(3, moved.Split(Steps).Length - 1);
        Assert.Contains($"{Grows} {Steps} LoadLocal:3 LoadInt32 BranchIfLessThanSigned>3 {LoadsCount} Branch>", moved, StringComparison.Ordinal);
        Assert.Contains($"Nop {Grows} {Steps} LoadLocal:3 LoadInt32 BranchIfLessThanSigned>3 {LoadsCount} LoadInt32", moved, StringComparison.Ordinal);
    }

    [Fact]
    public void LoopsThatFollowEachOtherAreEachDone()
    {
        var body = Body(static code => Ahead(TwoLoops(code)).Int(0).Return());

        Assert.Equal(4, Moved(body).Split(Steps).Length - 1);

        static CilBuilder TwoLoops(CilBuilder code) => Named(Named(code, "first"), "second");
    }

    [Fact]
    public void ALoopAroundAnotherIsDone()
    {
        var moved = Moved(Loop(body: static code => Rarely(code.Loop(3, static inner => inner.Op(CilOperation.Nop)))));

        // The inner loop's step, the outer loop's own, and the rare block's.
        Assert.Equal(3, moved.Split(Steps).Length - 1);
    }

    // To the outer loop these are two blocks that go on at different places.
    [Fact]
    public void OfNestedLoopsThatLoadTheSameTheInnerOneIsDone()
    {
        var moved = Moved(Loop(body: static code => Rarely(Named(code, "inner"))));

        Assert.Equal(3, moved.Split(Steps).Length - 1);
    }

    public static TheoryData<string> Allowed() => [.. Tails.Keys];

    // What a step may do.
    [Theory]
    [MemberData(nameof(Allowed))]
    public void AStepThatLeavesWhatTheLoadsUseAloneIsCopied(string step) =>
        Assert.Contains("BranchIfLessThanSigned>3 " + LoadsCount, Moved(Loop(step: Tails[step])), StringComparison.Ordinal);

    // Instructions without an operand, so none that names a local. No body the compiler reads holds a switch.
    [Fact]
    public void AStepOnlyWorksOutNumbersAndStoresThem()
    {
        const int Rest = 15;
        var copied = Enum.GetValues<CilOperation>().Where(static operation => operation != CilOperation.Switch).Where(operation =>
        {
            var layout = LayoutOf(Loop(step: code => code.Op(operation)));
            Assert.Equal(operation, layout.Instructions[Rest].Operation);
            return new LoopTailReader().CanRunAheadOf(layout, new RoslynLoopFinder().Find(layout).Single(), Rest, []);
        });

        Assert.Equal(
            [
                CilOperation.Nop, CilOperation.LoadArgument, CilOperation.StoreArgument, CilOperation.LoadInt32, CilOperation.LoadInt64,
                CilOperation.Duplicate, CilOperation.Add, CilOperation.Subtract, CilOperation.ConvertInt32, CilOperation.LoadArrayLength,
            ], copied);
    }

    public static TheoryData<string> Refused() => [.. Loops.Keys];

    [Theory]
    [MemberData(nameof(Refused))]
    public void ALoopThatWouldDoSomethingElseStaysAsItIs(string loop)
    {
        var body = Loops[loop]();

        Assert.Same(body, Outliner().Rewrite(body));
    }

    [Fact]
    public void TheRareBlockOfALoopOverAnObjectsFieldsGoesBehindItToo()
    {
        const string LoadsStock = "LoadLocal:6 LoadField:stock StoreLocal:2";
        var body = ObjectLoop();

        var moved = ObjectOutliner().Rewrite(body);

        Stacks.Validate(Graphs.Build(moved));
        Assert.Equal($"{LoadsStock} Branch>12 LoadLocal:2 LoadArgument:0 BranchIfLessThanSigned>8 Branch>16 {Steps} " +
            $"LoadLocal:3 LoadInt32 BranchIfLessThanSigned>4 Branch>28 LoadLocal:6 Call {Steps} LoadLocal:3 LoadInt32 BranchIfLessThanSigned>0 " +
            $"{LoadsStock} LoadInt32 Return", Render(moved));
        Assert.Same(body, Outliner().Rewrite(body));
    }

    [Theory]
    [InlineData("the call", 16, 2, 7)]
    [InlineData("the step", 18, 4, 12)]
    [InlineData("the test", 22, 3, 16)]
    [InlineData("the block's loads, behind the loop", 25, 3, 9)]
    public void CodeThatMovesForAnObjectReportsTheLinesItWasAt(string moved, int place, int length, int from)
    {
        var body = ObjectLoop();

        var code = ObjectOutliner().Rewrite(body).Instructions.AsSpan(place, length).ToArray();

        Assert.NotEmpty(moved);
        Assert.Equal(body.Instructions.AsSpan(from, length).ToArray().Select(static instruction => (instruction.Operation, instruction.LineOffset)),
            code.Select(static instruction => (instruction.Operation, instruction.LineOffset)));
    }

    // The block goes behind the loop for the object's field. The struct's is loaded there too, ahead of the call with the object.
    [Fact]
    public void ALoopThatLoadsAnObjectsFieldAndAStructsMovesItsBlockOnce()
    {
        var body = ObjectLoop(ahead: static code => code.LoadWide().LoadStock(),
            body: static code => code.UnlessFull("over").Grow().LoadWide().Get(6).Call(Fill).LoadStock());

        var early = ObjectOutliner().Rewrite(body);
        var late = Outliner().Rewrite(early);

        Assert.NotSame(body, early);
        foreach (var moved in new[] { early, late })
        {
            Stacks.Validate(Graphs.Build(moved));
            var code = moved.Instructions;
            var loop = Enumerable.Range(0, code.Length).First(index =>
                code[index].Operand is CilOperand.BranchTarget { Offset: var target } && target < code[index].Offset);
            var calls = Enumerable.Range(0, code.Length).Where(index => code[index].Operation == CilOperation.Call).ToArray();
            Assert.Equal(2, calls.Length);
            Assert.All(calls, call => Assert.True(call > loop));
        }
    }

    [Fact]
    public void NothingMovesWhereItIsTurnedOff()
    {
        var body = Loop();

        Assert.Same(body, Outliner(enabled: false).Rewrite(body));
        Assert.Throws<ArgumentNullException>(() => Outliner().Rewrite(null!));
    }

    private static readonly Dictionary<string, Func<CilBuilder, CilBuilder>> Tails = new()
    {
        ["a step"] = Step,
        ["a local only the code ahead of the loop loads"] = static code => Step(code.Get(5).Set(5)),
        ["an argument"] = static code => Step(code.Argument(0).Int(1).Op(CilOperation.Subtract).Local(CilOperation.StoreArgument, 0)),
        ["a value stored twice"] = static code => Step(code.Get(3).Op(CilOperation.Duplicate).Set(3).Set(3)),
        ["as much as is copied"] = static code => Nops(code, 32 - 6),
    };

    private static readonly Dictionary<string, Func<CilMethodBody>> Loops = new()
    {
        ["a protected block"] = static () => Loop(regions: new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 3, 24, 1, Caught, null)),
        ["a proof of integer checks"] = static () => Loop() is var body ? body with { IntegerCheckProof = new(body.Instructions, [], []) } : null!,
        ["no call"] = static () => Loop(body: static code => code.UnlessFull("over").Of(0).Drop().LoadCount()),
        ["a call only elsewhere"] = static () => Loop(body: static code => code.UnlessFull("over").Of(0).Drop().LoadCount(),
            ahead: static code => Ahead(code.Grow())),
        ["no loads after the call"] = static () => Loop(body: static code => code.UnlessFull("over").Grow()),
        ["nothing loaded ahead of the loop"] = static () => Loop(ahead: static code => code.Op(CilOperation.Nop)),
        ["loads ahead of the loop that one path to it skips"] = static () => Loop(ahead: static code =>
            Ahead(code.Argument(0).Branch(CilOperation.BranchIfTrue, "enter")).Label("enter")),
        ["another struct's field ahead of the loop"] = static () => Loop(ahead: static code => code.Of(1).Read(Count).Set(2)),
        ["another field ahead of the loop"] = static () => Loop(ahead: static code => code.Of(0).Read(Item).Drop().Of(0).Inner(Segment).Read(Length).Set(2)),
        ["a block each iteration runs"] = static () => Loop(body: static code => code.Grow().LoadCount().Branch(CilOperation.Branch, "over")),
        ["rare blocks that load different fields"] = static () => Loop(body: static code => code.UnlessFull("next").Grow().LoadCount()
            .Branch(CilOperation.Branch, "over").Label("next").UnlessFull("over").Grow().LoadWide()),
        ["rare blocks that load one and two fields"] = static () => Loop(body: static code => code.UnlessFull("next").Grow().LoadCount()
            .Branch(CilOperation.Branch, "over").Label("next").UnlessFull("over").Grow().LoadWide().LoadCount()),
        ["rare blocks that go on at different places"] = static () => Loop(body: static code => code.UnlessFull("next").Grow().LoadCount()
            .Branch(CilOperation.Branch, "over").Label("next").UnlessFull("over").Grow().LoadCount().Branch(CilOperation.Branch, "test")),
        ["a rare block that skips the step and then goes back"] = static () => Loop(body: static code => code.UnlessFull("over").Grow().LoadCount()
            .Branch(CilOperation.Branch, "start")),
        ["a rare block that leaves the loop"] = static () => Loop(body: static code => code.UnlessFull("over").Grow().LoadCount()
            .Branch(CilOperation.Branch, "out"), closes: CilOperation.BranchIfLessThanSigned, test: static code => code.Get(3).Int(10)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "out").Get(3).Int(10).Branch(CilOperation.BranchIfLessThanSigned, "start")
            .Label("out").Int(0).Int(1)),
        ["a rare block that goes to the middle of the test"] = static () => Loop(body: static code => code.UnlessFull("over").Grow().LoadCount()
            .Branch(CilOperation.Branch, "middle"), test: static code => Test(code.Op(CilOperation.Nop).Label("middle"))),
        ["a rare block that goes out ahead of the loop"] = static () => Loop(ahead: static code => Ahead(code.Label("again").Op(CilOperation.Nop)),
            body: static code => code.UnlessFull("over").Grow().LoadCount().Branch(CilOperation.Branch, "again")),
        ["a step that reads what is loaded"] = static () => Loop(step: static code => Step(code.Get(2).Set(3))),
        ["a step that writes what is loaded"] = static () => Loop(step: static code => Step(code.Get(3).Set(2))),
        ["a step that reads the struct"] = static () => Loop(step: static code => Step(code.Get(0).Set(1))),
        ["a step that writes the struct"] = static () => Loop(step: static code => Step(code.Get(1).Set(0))),
        ["a step that calls"] = static () => Loop(step: static code => Step(code.Of(1).Call(Harmless))),
        ["a step that is branched into"] = static () => Loop(body: static code => Rarely(code.Argument(0).Branch(CilOperation.BranchIfTrue, "middle")),
            step: static code => Step(code.Op(CilOperation.Nop).Label("middle"))),
        ["a step longer than what is copied"] = static () => Loop(step: static code => Nops(code, 32 - 5)),
        ["a test that stores its local"] = static () => Loop(step: static code => code,
            test: static code => code.Get(3).Int(1).Op(CilOperation.Add).Op(CilOperation.Duplicate).Set(3).Int(10)),
        ["a test that stores an argument"] = static () => Loop(
            test: static code => code.Argument(0).Int(1).Op(CilOperation.Subtract).Local(CilOperation.StoreArgument, 0).Get(3).Int(10)),
        ["a test that leaves a value on the stack"] = static () => Loop(body: static code => Rarely(code.Drop()),
            test: static code => code.Int(7).Get(3).Int(10)),
        ["a loop that always goes back"] = static () => Loop(test: static code => code.Op(CilOperation.Nop), closes: CilOperation.Branch),
        ["a loop that goes back with a leave"] = static () => Loop(test: static code => code.Op(CilOperation.Nop), closes: CilOperation.Leave),
    };

    // A step, a test and as many more instructions.
    private static CilBuilder Nops(CilBuilder code, int count) =>
        Step(Enumerable.Repeat(code, count).Aggregate(static (code, _) => code.Op(CilOperation.Nop)).Op(CilOperation.Nop));

    private static CilBuilder Named(CilBuilder code, string name) =>
        Test(Step(Ahead(code).Branch(CilOperation.Branch, $"{name}.test").Label($"{name}.start").UnlessFull($"{name}.over").Grow().LoadCount()
            .Label($"{name}.over")).Label($"{name}.test")).Branch(CilOperation.BranchIfLessThanSigned, $"{name}.start");

    private static string Moved(CilMethodBody body)
    {
        var moved = Outliner().Rewrite(body);
        Stacks.Validate(Graphs.Build(moved));
        return Render(moved);
    }
}
