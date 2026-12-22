// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Which loops the prover finds to finish: a counter local or argument of a full-width type, stepped by one once per
// iteration, the step perhaps before another store, tested once per iteration against a bound the loop leaves alone
// or, by brtrue or brfalse of the counter alone, against zero, with any relation the branch reads, either way round
// and either branch direction. An inclusive test finishes only against a constant short of the type's last value; any
// other test ends at the latest when the counter wraps around. Narrow counters, other steps, tests that do
// not run once per iteration, bounds the loop writes or addresses, and arguments it stores to or addresses do not.
public sealed class FiniteLoopProverTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");

    // An int counter, uint, long, ulong, native int, native uint and byte counters, and an int bound.
    private static readonly ImmutableArray<CliTypeIdentity> Locals =
    [
        CliTypeIdentity.Primitive("i4", CliValueKind.I4), CliTypeIdentity.Primitive("u4", CliValueKind.I4),
        CliTypeIdentity.Primitive("i8", CliValueKind.I8), CliTypeIdentity.Primitive("u8", CliValueKind.I8),
        CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt),
        CliTypeIdentity.Primitive("nativeuint", CliValueKind.NativeInt), CliTypeIdentity.Primitive("u1", CliValueKind.I4),
        CliTypeIdentity.Primitive("i4", CliValueKind.I4),
    ];

    private const int Bound = 7;

    public static TheoryData<string, bool> Shapes() => new()
    {
        { "beq", true }, { "bne", true }, { "blt.un", true }, { "ble", true }, { "ble.un", true }, { "bgt", true },
        { "bgt.un", true }, { "bge", true }, { "bge.un", true }, { "ble of the largest int", false },
        { "ble.un of the largest uint", false }, { "bge of the smallest int", false }, { "bge.un of zero", false },
        { "long ble", true }, { "long ble of the largest", false }, { "long bge of the smallest", false },
        { "ulong blt.un", true }, { "uint blt", true }, { "native int blt", true }, { "native int ble", false },
        { "native uint blt", true }, { "brtrue of ceq", true }, { "brtrue of clt.un", true }, { "brtrue of cgt", true },
        { "brtrue of cgt.un", true }, { "brfalse of ceq", true }, { "brtrue of a local", true },
        { "brfalse of a local", true }, { "brtrue of a long local", true }, { "brtrue of a byte local", false },
        { "brtrue of a local the loop leaves alone", false }, { "leaves on brfalse of a local", true }, { "bound from a call", false },
        { "bound from an argument address", false }, { "bge of an argument", false },
        { "leaves on beq", true }, { "leaves on bne", true }, { "leaves on blt", true }, { "leaves on bge", true },
        { "leaves on ble", true }, { "leaves on bgt", true }, { "leaves on bgt of the largest int", false },
        { "leaves on blt of the smallest int", false }, { "bound first in blt", true }, { "bound first in ble", true },
        { "bound first in bge", true }, { "bound first in beq", true }, { "static field bound", true },
        { "local bound", true }, { "local bound addressed", false }, { "local bound stored", false },
        { "argument bound", true }, { "argument bound stored", false }, { "argument bound addressed", false },
        { "counter addressed", false }, { "counter stored twice", false }, { "one plus the counter", true },
        { "counter minus one", true }, { "one minus the counter", false }, { "counter plus two", false },
        { "counter set from another local", false },
        { "step across blocks", false }, { "test without a local", false }, { "byte counter", false },
        { "body without local types", false }, { "two latches", true }, { "exit test on one arm", false },
        { "test in a nested loop", false }, { "no edge back", false }, { "C# long loop", true },
        { "C# long loop counting down", true }, { "long counter minus one", true }, { "long ble of a widened int", true }, { "int ble of a native int constant", true },
        { "int ble of a native int.MaxValue", false }, { "ulong ble.un of conv.u8 -1", true },
        { "ulong bge.un of widened zero", false }, { "long step of conv.u8 -1", false }, { "native int step of conv.i", true },
        { "native uint step of conv.u 1", true }, { "native uint step of conv.u -1", false },
        { "widened bound first", true }, { "clt of a widened bound", true }, { "widened bound entered", false },
        { "widened step entered", false },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ShapeFinishesAsExpected(string shape, bool finishes) =>
        Assert.Equal(finishes, Proves(Shape(shape), shape == "test in a nested loop"));

    // A counter may be an argument, named by its IL number: argument 0 of a static method, argument 1 (the first
    // parameter) of an instance one, whose argument 0 is `this`. It is declared a full-width integer: a struct's `this`
    // and a ref int, addresses stepped and compared with a native int as valid IL may, and a short are not, and their
    // loops stay. An argument the loop stores twice, or takes the address of, counts no
    // better than such a local.
    public static TheoryData<string, bool> ArgumentShapes() => new()
    {
        { "int argument", true }, { "long argument", true }, { "instance method's first parameter", true },
        { "this", false }, { "short argument", false }, { "ref int argument", false },
        { "argument stored twice", false }, { "argument addressed", false }, { "self tail call", true },
        { "self tail call testing its total", false },
    };

    [Theory]
    [MemberData(nameof(ArgumentShapes))]
    public void ArgumentCounterFinishesAsExpected(string shape, bool finishes) =>
        Assert.Equal(finishes, Proves(ArgumentShape(shape), nested: false));

    private static bool Proves(CilMethodBody body, bool nested)
    {
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var dominators = dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var starts = graph.Blocks.Select(block => CilInstructionIndex.Of(body.Instructions, block.Instructions[0])).ToArray();
        var loops = new ControlFlowNaturalLoopAnalyzer(dominance).Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var blocks = loops.IsEmpty ? [graph.Entry.Index] : loops.MaxBy(static loop => loop.Count)!;
        var header = blocks.Single(block => blocks.All(other => dominators.Dominates(block, other)));

        return Prover().Finishes(new LoopMethod(body, graph, dominators, starts, LoopFixture.Producers(body, graph)),
            new NaturalLoop(header, blocks, new Blocks(nested)), new Ranges(body, null));
    }

    // A <= or >= test of a bound that is not a constant finishes when the range the bound holds at the test leaves out
    // the value the counter never passes; the range of the counter's own operand does not count, and a constant bound
    // decides without asking. Rows: shape, the bound's range, whether it finishes.
    public static TheoryData<string, long, long, bool> BoundRanges() => new()
    {
        { "ble of a local", 9, 14, true }, { "ble of a local", 0, int.MaxValue, false },
        { "bge of a local", -5, 5, true }, { "bge of a local", int.MinValue, 0, false },
        { "ble.un of a local", 0, 100, true }, { "ble.un of a local", -10, -2, true }, { "ble.un of a local", -1, 3, false },
        { "bge.un of a local", 1, 10, true }, { "bge.un of a local", -3, -1, true }, { "bge.un of a local", 0, 10, false },
        { "long ble of a local", 0, 100, true }, { "long ble of a local", 0, int.MaxValue, true },
        { "long ble of a local", 0, long.MaxValue, false }, { "long bge of a local", -100, 0, true },
        { "long bge of a local", int.MinValue, 0, true }, { "long bge of a local", long.MinValue, 0, false },
        { "bound first", 9, 14, true }, { "bound first", 0, int.MaxValue, false },
        { "native int ble of a local", 0, 10, false }, { "ble of the largest int", 0, 10, false },
    };

    [Theory]
    [MemberData(nameof(BoundRanges))]
    public void BoundRangeDecides(string shape, long low, long high, bool finishes)
    {
        var body = Shape(shape);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var dominators = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()).Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var starts = graph.Blocks.Select(block => CilInstructionIndex.Of(body.Instructions, block.Instructions[0])).ToArray();
        var blocks = new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()))
            .Analyze(graph, graph.Entry.Index, graph.ReachableBlocks).Single();
        var header = blocks.Single(block => blocks.All(other => dominators.Dominates(block, other)));
        // The counter's operand holds a range that would turn the answer round were it read as the bound's.
        var bound = new IntegerRange(low, high);
        var counter = finishes ? new IntegerRange(long.MinValue, long.MaxValue) : new IntegerRange(1, 1);
        var ranges = new Ranges(body, shape == "bound first" ? (bound, counter) : (counter, bound));

        var proven = Prover().Finishes(new LoopMethod(body, graph, dominators, starts, LoopFixture.Producers(body, graph)),
            new NaturalLoop(header, blocks, new Blocks(false)), ranges);

        Assert.Equal(finishes, proven);
        Assert.All(ranges.Asked, index => Assert.True(body.Instructions[index].Operand is CilOperand.BranchTarget));
        if (shape is "ble of the largest int" or "native int ble of a local") Assert.Empty(ranges.Asked);
        else Assert.NotEmpty(ranges.Asked);
    }

    // The prover with the readers the optimizer gives it.
    private static FiniteLoopProver Prover()
    {
        var constants = new IntegerConstantReader();
        var operands = new OperandPairReader(constants);
        var slots = new SlotAccessReader();
        return new FiniteLoopProver(new LoopWriteSummarizer(slots), new LoopExitTestReader(operands),
            new CounterStepReader(operands, constants, slots), constants, slots, new SlotDeclaredTypeReader(new ArgumentTypeReader()));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var prover = Prover();
        var body = Shape("beq");
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var dominators = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())
            .Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);

        Assert.Throws<ArgumentNullException>(() => prover.Finishes(null!, new NaturalLoop(0, [0], new Blocks(false)), new Ranges(body, null)));
        Assert.Throws<ArgumentNullException>(() => prover.Finishes(new LoopMethod(body, graph, dominators, [], LoopFixture.Producers(body, graph)), null!, new Ranges(body, null)));
        Assert.Throws<ArgumentNullException>(() => prover.Finishes(new LoopMethod(body, graph, dominators, [], LoopFixture.Producers(body, graph)),
            new NaturalLoop(0, [0], new Blocks(false)), null!));

        var constants = new IntegerConstantReader();
        var operands = new OperandPairReader(constants);
        var slots = new SlotAccessReader();
        var writes = new LoopWriteSummarizer(slots);
        var tests = new LoopExitTestReader(operands);
        var steps = new CounterStepReader(operands, constants, slots);
        Assert.Throws<ArgumentNullException>(() => new FiniteLoopProver(null!, tests, steps, constants, slots, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
        Assert.Throws<ArgumentNullException>(() => new FiniteLoopProver(writes, null!, steps, constants, slots, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
        Assert.Throws<ArgumentNullException>(() => new FiniteLoopProver(writes, tests, null!, constants, slots, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
        Assert.Throws<ArgumentNullException>(() => new FiniteLoopProver(writes, tests, steps, null!, slots, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
        Assert.Throws<ArgumentNullException>(() => new FiniteLoopProver(writes, tests, steps, constants, null!, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
    }

    private static CilMethodBody Shape(string shape) => shape switch
    {
        "beq" => Rotated(0, Stays(CilOperation.BranchIfEqual)),
        "bne" => Rotated(0, Stays(CilOperation.BranchIfNotEqual)),
        "blt.un" => Rotated(0, Stays(CilOperation.BranchIfLessThanUnsigned)),
        "ble" => Rotated(0, Stays(CilOperation.BranchIfLessThanOrEqualSigned)),
        "ble.un" => Rotated(0, Stays(CilOperation.BranchIfLessThanOrEqualUnsigned)),
        "bgt" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanSigned)),
        "bgt.un" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanUnsigned)),
        "bge" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanOrEqualSigned)),
        "bge.un" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanOrEqualUnsigned)),
        "ble of the largest int" => Rotated(0, Stays(CilOperation.BranchIfLessThanOrEqualSigned, Int(int.MaxValue))),
        "ble.un of the largest uint" => Rotated(1, Stays(CilOperation.BranchIfLessThanOrEqualUnsigned, Int(-1), counter: 1)),
        "bge of the smallest int" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanOrEqualSigned, Int(int.MinValue))),
        "bge.un of zero" => Rotated(1, Stays(CilOperation.BranchIfGreaterThanOrEqualUnsigned, Int(0), counter: 1)),
        "long ble" => Rotated(2, Stays(CilOperation.BranchIfLessThanOrEqualSigned, Long(10), counter: 2)),
        "long ble of the largest" => Rotated(2, Stays(CilOperation.BranchIfLessThanOrEqualSigned, Long(long.MaxValue), counter: 2)),
        "long bge of the smallest" => Rotated(2,
            Stays(CilOperation.BranchIfGreaterThanOrEqualSigned, Long(long.MinValue), counter: 2)),
        "ulong blt.un" => Rotated(3, Stays(CilOperation.BranchIfLessThanUnsigned, Long(10), counter: 3)),
        "uint blt" => Rotated(1, Stays(CilOperation.BranchIfLessThanSigned, counter: 1)),
        "native int blt" => Rotated(4, Stays(CilOperation.BranchIfLessThanSigned, counter: 4)),
        "native int ble" => Rotated(4, Stays(CilOperation.BranchIfLessThanOrEqualSigned, counter: 4)),
        "native uint blt" => Rotated(5, Stays(CilOperation.BranchIfLessThanUnsigned, counter: 5)),
        "brtrue of ceq" => Rotated(0, Compared(CilOperation.CompareEqual, CilOperation.BranchIfTrue)),
        "brtrue of clt.un" => Rotated(0, Compared(CilOperation.CompareLessThanUnsigned, CilOperation.BranchIfTrue)),
        "brtrue of cgt" => Rotated(0, Compared(CilOperation.CompareGreaterThanSigned, CilOperation.BranchIfTrue)),
        "brtrue of cgt.un" => Rotated(0, Compared(CilOperation.CompareGreaterThanUnsigned, CilOperation.BranchIfTrue)),
        "brfalse of ceq" => Rotated(0, Compared(CilOperation.CompareEqual, CilOperation.BranchIfFalse)),
        "brtrue of a local" => Rotated(0, static code => code.Local(CilOperation.LoadLocal, 0)
            .Branch(CilOperation.BranchIfTrue, "start")),
        "brfalse of a local" => Rotated(0, static code => code.Local(CilOperation.LoadLocal, 0)
            .Branch(CilOperation.BranchIfFalse, "start")),
        "brtrue of a long local" => Rotated(2, static code => code.Local(CilOperation.LoadLocal, 2)
            .Branch(CilOperation.BranchIfTrue, "start")),
        "brtrue of a byte local" => Rotated(6, static code => code.Local(CilOperation.LoadLocal, 6)
            .Branch(CilOperation.BranchIfTrue, "start")),
        "brtrue of a local the loop leaves alone" => Rotated(0, static code => code.Local(CilOperation.LoadLocal, 7)
            .Branch(CilOperation.BranchIfTrue, "start")),
        "leaves on brfalse of a local" => Rotated(0, static code => code.Local(CilOperation.LoadLocal, 0)
            .Branch(CilOperation.BranchIfFalse, "done").Branch(CilOperation.Branch, "start")),
        "bound from a call" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned,
            static code => code.Op(CilOperation.Call, new CilOperand.Entity(LoopFixture.Next)))),
        // A native int counter, as only a native int or an address may be compared with an address.
        "bound from an argument address" => Rotated(4, Stays(CilOperation.BranchIfLessThanSigned,
            static code => code.Local(CilOperation.LoadArgumentAddress, 0), counter: 4)),
        "bge of an argument" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanOrEqualSigned, Argument)),
        "leaves on beq" => Rotated(0, Leaves(CilOperation.BranchIfEqual)),
        "leaves on bne" => Rotated(0, Leaves(CilOperation.BranchIfNotEqual)),
        "leaves on blt" => Rotated(0, Leaves(CilOperation.BranchIfLessThanSigned)),
        "leaves on bge" => Rotated(0, Leaves(CilOperation.BranchIfGreaterThanOrEqualSigned)),
        "leaves on ble" => Rotated(0, Leaves(CilOperation.BranchIfLessThanOrEqualSigned)),
        "leaves on bgt" => Rotated(0, Leaves(CilOperation.BranchIfGreaterThanSigned)),
        "leaves on bgt of the largest int" => Rotated(0, Leaves(CilOperation.BranchIfGreaterThanSigned, int.MaxValue)),
        "leaves on blt of the smallest int" => Rotated(0, Leaves(CilOperation.BranchIfLessThanSigned, int.MinValue)),
        "bound first in blt" => Rotated(0, BoundFirst(CilOperation.BranchIfLessThanSigned)),
        "bound first in ble" => Rotated(0, BoundFirst(CilOperation.BranchIfLessThanOrEqualSigned)),
        "bound first in bge" => Rotated(0, BoundFirst(CilOperation.BranchIfGreaterThanOrEqualSigned)),
        "bound first in beq" => Rotated(0, BoundFirst(CilOperation.BranchIfEqual)),
        "static field bound" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned,
            static code => code.Op(CilOperation.LoadStaticField, new CilOperand.Entity(new(Assembly, 0x04000001))))),
        "local bound" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned, LocalBound)),
        "local bound addressed" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned, LocalBound),
            before: static code => code.Local(CilOperation.LoadLocalAddress, Bound).Op(CilOperation.Pop)),
        "local bound stored" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned, LocalBound),
            before: static code => code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreLocal, Bound)),
        "argument bound" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned, Argument)),
        "argument bound stored" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned, Argument),
            before: static code => code.Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreArgument, 0)),
        "argument bound addressed" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned, Argument),
            before: static code => code.Local(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.Pop)),
        "counter addressed" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned),
            before: static code => code.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)),
        "counter stored twice" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned),
            before: static code => code.Step(0, 1)),
        "one plus the counter" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned),
            step: static code => code.Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add)
                .Local(CilOperation.StoreLocal, 0)),
        "counter minus one" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanSigned),
            step: static code => code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract)
                .Local(CilOperation.StoreLocal, 0)),
        "one minus the counter" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned),
            step: static code => code.Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Subtract)
                .Local(CilOperation.StoreLocal, 0)),
        "counter plus two" => Rotated(0, Stays(CilOperation.BranchIfNotEqual), step: static code => code.Step(0, 2)),
        // i = j + 1 stores i once per iteration but never moves it past j + 1, so the loop can run forever.
        "counter set from another local" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned),
            step: static code => code.Local(CilOperation.LoadLocal, Bound).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
                .Local(CilOperation.StoreLocal, 0)),
        "step across blocks" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned),
            step: static code => code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 0)
                .Branch(CilOperation.BranchIfTrue, "add").Label("add").Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add)
                .Local(CilOperation.StoreLocal, 0)),
        "test without a local" => Rotated(0, static code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfLessThanSigned, "start")),
        "byte counter" => Rotated(6, Stays(CilOperation.BranchIfLessThanSigned, counter: 6)),
        "body without local types" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned)) with { LocalSignatureTypes = [] },
        // while (counter < 10) { counter++; if (n) continue; } with two edges back.
        "two latches" => Body(static code => Init(code, 0).Label("start").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "done").Step(0, 1).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "other").Branch(CilOperation.Branch, "start").Label("other")
            .Branch(CilOperation.Branch, "start").Label("done")),
        "exit test on one arm" => Body(static code => Init(code, 0).Label("start").Step(0, 1).Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "skip").Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "done").Label("skip").Branch(CilOperation.Branch, "start")
            .Label("done")),
        "test in a nested loop" => Rotated(0, Stays(CilOperation.BranchIfLessThanSigned)),
        "no edge back" => Body(static code => code.Op(CilOperation.Nop)),
        // for (long i = 0; i < 10; i++) {} and for (long i = 0; i > -10; i--) {}, as C# writes them.
        "C# long loop" => Rotated(2, Stays(CilOperation.BranchIfLessThanSigned, Widened(10, CilOperation.ConvertInt64), counter: 2),
            step: WidenedStep(2, 1, CilOperation.ConvertInt64)),
        "C# long loop counting down" => Rotated(2, Stays(CilOperation.BranchIfGreaterThanSigned,
            Widened(-10, CilOperation.ConvertInt64), counter: 2), step: WidenedStep(2, -1, CilOperation.ConvertInt64)),
        // An ldc.i8 -1 step, as a long's -= 1L is.
        "long counter minus one" => Rotated(2, Stays(CilOperation.BranchIfGreaterThanSigned, Long(-10), counter: 2),
            step: static code => code.Step(2, -1, wide: true)),
        "ble of a local" => Rotated(0, Stays(CilOperation.BranchIfLessThanOrEqualSigned, LocalBound)),
        "bge of a local" => Rotated(0, Stays(CilOperation.BranchIfGreaterThanOrEqualSigned, LocalBound)),
        "ble.un of a local" => Rotated(1, Stays(CilOperation.BranchIfLessThanOrEqualUnsigned, LocalBound, counter: 1)),
        "bge.un of a local" => Rotated(1, Stays(CilOperation.BranchIfGreaterThanOrEqualUnsigned, LocalBound, counter: 1)),
        "long ble of a local" => Rotated(2, Stays(CilOperation.BranchIfLessThanOrEqualSigned,
            static code => code.Local(CilOperation.LoadLocal, 3), counter: 2)),
        "long bge of a local" => Rotated(2, Stays(CilOperation.BranchIfGreaterThanOrEqualSigned,
            static code => code.Local(CilOperation.LoadLocal, 3), counter: 2)),
        // bound >= counter, which is counter <= bound.
        "bound first" => Rotated(0, static code => LocalBound(code).Local(CilOperation.LoadLocal, 0)
            .Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "start")),
        "native int ble of a local" => Rotated(4, Stays(CilOperation.BranchIfLessThanOrEqualSigned,
            static code => code.Local(CilOperation.LoadLocal, 5), counter: 4), step: WidenedStep(4, 1, CilOperation.ConvertNativeInt)),
        "long ble of a widened int" => Rotated(2, Stays(CilOperation.BranchIfLessThanOrEqualSigned,
            Widened(int.MaxValue, CilOperation.ConvertInt64), counter: 2)),
        // An int32 counter may compare with a native int (ECMA-335 III.1.5); an ldc.i4 widened by conv.i keeps int32's
        // range, so the counter reaches 10 and leaves as an int32 comparison would.
        "int ble of a native int constant" => Rotated(0, Stays(CilOperation.BranchIfLessThanOrEqualSigned,
            Widened(9, CilOperation.ConvertNativeInt))),
        // The int32 counter never passes int.MaxValue however wide the comparison reads it.
        "int ble of a native int.MaxValue" => Rotated(0, Stays(CilOperation.BranchIfLessThanOrEqualSigned,
            Widened(int.MaxValue, CilOperation.ConvertNativeInt))),
        // conv.u8 of -1 is 2^32 - 1, not the largest ulong, so the counter passes it.
        "ulong ble.un of conv.u8 -1" => Rotated(3, Stays(CilOperation.BranchIfLessThanOrEqualUnsigned,
            Widened(-1, CilOperation.ConvertInt64Unsigned), counter: 3)),
        "ulong bge.un of widened zero" => Rotated(3, Stays(CilOperation.BranchIfGreaterThanOrEqualUnsigned,
            Widened(0, CilOperation.ConvertInt64), counter: 3)),
        "long step of conv.u8 -1" => Rotated(2, Stays(CilOperation.BranchIfNotEqual, Long(10), counter: 2),
            step: WidenedStep(2, -1, CilOperation.ConvertInt64Unsigned)),
        "native int step of conv.i" => Rotated(4, Stays(CilOperation.BranchIfLessThanSigned, counter: 4),
            step: WidenedStep(4, 1, CilOperation.ConvertNativeInt)),
        "native uint step of conv.u 1" => Rotated(5, Stays(CilOperation.BranchIfLessThanUnsigned, counter: 5),
            step: WidenedStep(5, 1, CilOperation.ConvertNativeUInt)),
        // conv.u of -1 is 2^32 - 1 or 2^64 - 1, as wide as the target's native int.
        "native uint step of conv.u -1" => Rotated(5, Stays(CilOperation.BranchIfNotEqual, counter: 5),
            step: WidenedStep(5, -1, CilOperation.ConvertNativeUInt)),
        "widened bound first" => Rotated(2, static code => Widened(10, CilOperation.ConvertInt64)(code)
            .Local(CilOperation.LoadLocal, 2).Branch(CilOperation.BranchIfGreaterThanSigned, "start")),
        "clt of a widened bound" => Rotated(2, static code => Widened(10, CilOperation.ConvertInt64)(code.Local(CilOperation.LoadLocal, 2))
            .Op(CilOperation.CompareLessThanSigned).Branch(CilOperation.BranchIfTrue, "start")),
        // The conversion starts a block another path enters with other values (another local, a step of 2), so the
        // ldc.i4 just before it, and what is before that, are not its block's operands.
        "widened bound entered" => Rotated(2, static code => code.Local(CilOperation.LoadArgument, 0)
            .Branch(CilOperation.BranchIfTrue, "other").Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 10)
            .Label("widen").Op(CilOperation.ConvertInt64).Branch(CilOperation.BranchIfLessThanSigned, "start")
            .Branch(CilOperation.Branch, "done").Label("other").Local(CilOperation.LoadLocal, 3).Op(CilOperation.LoadInt32, 20)
            .Branch(CilOperation.Branch, "widen")),
        "widened step entered" => Rotated(2, Stays(CilOperation.BranchIfNotEqual, Long(10), counter: 2),
            step: static code => code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "other")
                .Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 1).Label("widen").Op(CilOperation.ConvertInt64)
                .Op(CilOperation.Add).Local(CilOperation.StoreLocal, 2).Branch(CilOperation.Branch, "test").Label("other")
                .Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 2).Branch(CilOperation.Branch, "widen").Label("test")),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static CilMethodBody ArgumentShape(string shape)
    {
        var i4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        return shape switch
        {
            "int argument" => ArgumentLoop(instance: false, i4, 0),
            "long argument" => ArgumentLoop(instance: false, CliTypeIdentity.Primitive("i8", CliValueKind.I8), 0, wide: true),
            "instance method's first parameter" => ArgumentLoop(instance: true, i4, 1),
            "this" => ArgumentLoop(instance: true, i4, 0, address: true),
            "short argument" => ArgumentLoop(instance: false, CliTypeIdentity.Primitive("i2", CliValueKind.I4), 0),
            "ref int argument" => ArgumentLoop(instance: false, CliTypeIdentity.ManagedByReference(i4), 0, address: true),
            "argument stored twice" => ArgumentLoop(instance: false, i4, 0,
                before: static code => code.Op(CilOperation.LoadInt32, 3).Local(CilOperation.StoreArgument, 0)),
            "argument addressed" => ArgumentLoop(instance: false, i4, 0,
                before: static code => code.Local(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.Pop)),
            "self tail call" => TailCallLoop(tested: 0),
            "self tail call testing its total" => TailCallLoop(tested: 1),
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
    }

    // Run(int n, int total) => n == 0 ? 0 : Run(n - 1, total + n * 3), as the tail call looper leaves it: the test,
    // brfalse of one argument; both new values computed, then stored right to left, so n's step comes before the
    // store of total.
    private static CilMethodBody TailCallLoop(int tested)
    {
        var i4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true,
            new MethodSignatureModel(i4, [i4, i4]), 1);
        var code = new CilBuilder().Label("start").Local(CilOperation.LoadArgument, tested).Branch(CilOperation.BranchIfFalse, "done")
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract)
            .Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 3)
            .Op(CilOperation.Multiply).Op(CilOperation.Add).Local(CilOperation.StoreArgument, 1)
            .Local(CilOperation.StoreArgument, 0).Branch(CilOperation.Branch, "start")
            .Label("done").Op(CilOperation.LoadInt32, 0).Return();
        return new(method, 8, [.. Locals.Select(local => local.StackKind)], code.Build()) { LocalSignatureTypes = Locals };
    }

    // Run(parameter n), static or not: do { before; argument += 1; } while (argument < 10); return 0. An address counter
    // is compared with 10 as a native int, and an instance method with one belongs to a struct, whose `this` is an
    // address.
    private static CilMethodBody ArgumentLoop(bool instance, CliTypeIdentity parameter, int counter, bool wide = false,
        Func<CilBuilder, CilBuilder>? before = null, bool address = false)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.Primitive("i4", CliValueKind.I4), [parameter]);
        var owner = address && instance ? LoopFixture.ValueType : new EntityKey(Assembly, 0x02000001);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), owner, "Run", !instance, signature, 1);
        var code = (before ?? (static code => code))(new CilBuilder().Label("start")).Local(CilOperation.LoadArgument, counter);
        code = (wide ? Long(1) : Int(1))(code).Op(CilOperation.Add).Local(CilOperation.StoreArgument, counter)
            .Local(CilOperation.LoadArgument, counter);
        code = (address ? Widened(10, CilOperation.ConvertNativeInt) : wide ? Long(10) : Int(10))(code)
            .Branch(CilOperation.BranchIfLessThanSigned, "start")
            .Op(CilOperation.LoadInt32, 0).Return();
        return new(method, 8, [.. Locals.Select(local => local.StackKind)], code.Build()) { LocalSignatureTypes = Locals };
    }

    // counter = 0; do { before; step; } while (test); return 0.
    private static CilMethodBody Rotated(int counter, Func<CilBuilder, CilBuilder> test,
        Func<CilBuilder, CilBuilder>? before = null, Func<CilBuilder, CilBuilder>? step = null) =>
        Body(code =>
        {
            code = (before ?? (static code => code))(Init(code, counter).Label("start"));
            return test((step ?? (inner => inner.Step(counter, 1, Wide(counter))))(code)).Label("done");
        });

    // Branch to the start on the relation, the counter first and the bound second.
    private static Func<CilBuilder, CilBuilder> Stays(CilOperation branch, Func<CilBuilder, CilBuilder>? bound = null,
        int counter = 0) =>
        code => (bound ?? Int(10))(code.Local(CilOperation.LoadLocal, counter)).Branch(branch, "start");

    // Leave on the relation, else go back to the start.
    private static Func<CilBuilder, CilBuilder> Leaves(CilOperation branch, int bound = 10) => code =>
        Int(bound)(code.Local(CilOperation.LoadLocal, 0)).Branch(branch, "done").Branch(CilOperation.Branch, "start");

    // Branch to the start on the relation, the bound first and the counter second.
    private static Func<CilBuilder, CilBuilder> BoundFirst(CilOperation branch) => code =>
        code.Op(CilOperation.LoadInt32, 10).Local(CilOperation.LoadLocal, 0).Branch(branch, "start");

    // A comparison of the counter with 10, then a branch on its result to the start.
    private static Func<CilBuilder, CilBuilder> Compared(CilOperation comparison, CilOperation branch) => code =>
        code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10).Op(comparison).Branch(branch, "start");

    private static Func<CilBuilder, CilBuilder> Int(int value) => code => code.Op(CilOperation.LoadInt32, value);

    // An ldc.i4 the conversion widens.
    private static Func<CilBuilder, CilBuilder> Widened(int value, CilOperation conversion) =>
        code => code.Op(CilOperation.LoadInt32, value).Op(conversion);

    // counter = counter + (widened step), as C# writes a long's or native int's ++ and --.
    private static Func<CilBuilder, CilBuilder> WidenedStep(int counter, int step, CilOperation conversion) =>
        code => Widened(step, conversion)(code.Local(CilOperation.LoadLocal, counter)).Op(CilOperation.Add)
            .Local(CilOperation.StoreLocal, counter);

    private static Func<CilBuilder, CilBuilder> Long(long value) =>
        code => code.Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(value));

    private static CilBuilder LocalBound(CilBuilder code) => code.Local(CilOperation.LoadLocal, Bound);

    private static CilBuilder Argument(CilBuilder code) => code.Local(CilOperation.LoadArgument, 0);

    private static bool Wide(int counter) => counter is 2 or 3;

    private static CilBuilder Init(CilBuilder code, int counter) => (Wide(counter)
        ? code.Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(0))
        : code.Op(CilOperation.LoadInt32, 0)).Local(CilOperation.StoreLocal, counter);

    // static int Run(int n): the code, then return 0.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        var code = write(new CilBuilder()).Op(CilOperation.LoadInt32, 0).Return();
        return new(method, 8, [.. Locals.Select(local => local.StackKind)], code.Build()) { LocalSignatureTypes = Locals };
    }

    private sealed class Blocks(bool all) : IMembership<int>
    {
        public bool Contains(int item) => all;
    }
    // The ranges every comparison's operands hold, recording the instructions it is asked about.
    private sealed class Ranges(CilMethodBody body, (IntegerRange Left, IntegerRange Right)? operands) : IComparedValueRanges
    {
        public List<int> Asked { get; } = [];

        public (IntegerRange Left, IntegerRange Right)? Find(int index)
        {
            Asked.Add(index);
            return body.Instructions[index].Operand is CilOperand.BranchTarget ? operands : null;
        }
    }
}

// The counter steps the prover tests compose.
internal static class FiniteLoopCil
{
    extension(CilBuilder code)
    {
        // local += step, in the local's width.
        public CilBuilder Step(int local, int step, bool wide) => wide
            ? code.Local(CilOperation.LoadLocal, local).Op(CilOperation.LoadInt64, new CilOperand.ConstantI8(step))
                .Op(CilOperation.Add).Local(CilOperation.StoreLocal, local)
            : code.Step(local, step);
    }
}
