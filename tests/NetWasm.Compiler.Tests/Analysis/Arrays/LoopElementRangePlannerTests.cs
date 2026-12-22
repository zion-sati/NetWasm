// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The range planner over in-memory bodies of static void Run(int[] a, int n), with its finder, bounds proof, condition
// reader, test writer and marker faked: which loops' accesses a test ahead of the loop covers, what it asks the writer
// for, and which indexes it marks.
public sealed class LoopElementRangePlannerTests
{
    [Fact]
    public void TestsTheRangeOfACountedLoopsAccessAndMarksItsIndex()
    {
        var shape = Shape.Of(Loop());
        var tests = new Tests();

        var plan = Plan(shape, tests: tests);

        var (head, ranges) = Assert.Single(plan);
        Assert.Equal(shape.Loop.Head, head);
        Assert.Equal(["LoadInt32 1"], Text(ranges.Failure));
        Assert.Equal(2, ranges.Stack);
        Assert.Equal([(true, 0)], ranges.Arrays);
        var (marked, mark) = Assert.Single(ranges.Marks);
        Assert.Equal(shape.Access.IndexEnd, marked);
        Assert.Equal(["LoadArgument 0", "Nop"], Text(mark));
        var written = Assert.Single(tests.Written);
        Assert.Same(shape.Range, written.Range);
        Assert.Null(written.Initial);
        Assert.Equal(("LoadArgument 0", 0, 0), (Text([written.Runs.Single().ArrayLoad])[0], written.Runs[0].MinOffset, written.Runs[0].MaxOffset));
    }

    // a[i + 2] and a[i - 1] make one run from -1 to 2, each index marked.
    [Fact]
    public void JoinsAnArraysAccessesIntoOneRun()
    {
        var code = Loop(body: b => Read(b, 0));
        var shape = Shape.Of(code);
        var second = Shape.AccessAt(code, 1);
        var tests = new Tests();

        var plan = Plan(shape, [shape.Access with { Offset = 2 }, second with { Offset = -1 }], tests: tests);

        var run = Assert.Single(Assert.Single(tests.Written).Runs);
        Assert.Equal((-1, 2), (run.MinOffset, run.MaxOffset));
        Assert.Equal([shape.Access.IndexEnd, second.IndexEnd], Assert.Single(plan).Value.Marks.Keys.Order());
    }

    // Accesses of two arrays make two runs, in slot order: locals before arguments.
    [Fact]
    public void MakesARunForEachArray()
    {
        var code = Loop(body: b => Read(b, 0, local: true));
        var shape = Shape.Of(code);
        var tests = new Tests();

        var plan = Plan(shape, [shape.Access, Shape.AccessAt(code, 1)], tests: tests);

        Assert.Equal(["LoadLocal 1", "LoadArgument 0"],
            Assert.Single(tests.Written).Runs.Select(static run => Text([run.ArrayLoad])[0]));
        Assert.Equal([(false, 1), (true, 0)], Assert.Single(plan).Value.Arrays);
    }

    // The arrays whose lengths the condition reads must be known not null ahead of the test too.
    [Fact]
    public void NamesTheArraysTheConditionReadsTheLengthsOf()
    {
        var shape = Shape.Of(Loop());
        var range = shape.Range with { Bound = [Local(1), Simple(CilOperation.LoadArrayLength), Simple(CilOperation.ConvertInt32)] };

        var plan = Plan(shape with { Range = range });

        Assert.Equal([(false, 1), (true, 0)], Assert.Single(plan).Value.Arrays);
    }

    [Fact]
    public void PlansNothingWithoutLoopsOrOpenAccesses()
    {
        var shape = Shape.Of(Loop());
        Assert.Empty(Plan(shape, loops: []));
        Assert.Empty(Plan(shape, []));
        // What the bounds proof proves needs no test.
        Assert.Empty(Plan(shape, proven: [shape.Access.Access]));
        // A loop the reader cannot read.
        Assert.Empty(Plan(shape, conditions: []));
    }

    public static TheoryData<string> Uncovered() =>
    [
        "counter stored in the body", "counter's address taken", "long counter", "array stored in the loop",
        "array's address taken", "bound stored in the loop", "bound's address taken", "a call in the bound",
        "counter in the bound", "length of no slot", "access past the update", "access before the head",
        "access of another counter", "array of no slot",
    ];

    [Theory]
    [MemberData(nameof(Uncovered))]
    public void LeavesAccessesATestCannotCover(string why)
    {
        var code = why switch
        {
            "counter stored in the body" => Loop(body: b => b.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)),
            "counter's address taken" => Loop(prologue: b => b.Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop)),
            "array stored in the loop" => Loop(body: b => b.Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreArgument, 0)),
            "array's address taken" => Loop(prologue: b => b.Local(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.Pop)),
            "bound stored in the loop" => Loop(body: b => b.Op(CilOperation.LoadInt32, 9).Local(CilOperation.StoreArgument, 1)),
            "bound's address taken" => Loop(prologue: b => b.Local(CilOperation.LoadArgumentAddress, 1).Op(CilOperation.Pop)),
            _ => Loop(),
        };
        var shape = Shape.Of(code);
        shape = why switch
        {
            "long counter" => shape with { Range = shape.Range with { Counter = 4 }, Access = shape.Access with { Counter = 4 } },
            "a call in the bound" => shape with { Range = shape.Range with { Bound = [Simple(CilOperation.Call)] } },
            "counter in the bound" => shape with { Range = shape.Range with { Bound = [Local(0)] } },
            "length of no slot" => shape with { Range = shape.Range with { Bound = [Simple(CilOperation.LoadArrayLength)] } },
            "access past the update" => shape with { Access = shape.Access with { CounterLoad = shape.Range.ReadsTo } },
            "access before the head" => shape with { Access = shape.Access with { Access = shape.Loop.Head - 1 } },
            "access of another counter" => shape with { Access = shape.Access with { Counter = 2 } },
            "array of no slot" => shape with { Access = shape.Access with { ArrayLoad = shape.Access.ArrayLoad + 2 } },
            _ => shape,
        };

        Assert.True(Plan(shape).Count == 0, why);
    }

    // A bound, its bases and its failure may hold constants, conversions, nops, sums, differences and comparisons.
    [Fact]
    public void TestsARangeOfEveryOperationAConditionMayHold()
    {
        var shape = Shape.Of(Loop());
        var range = shape.Range with
        {
            Bound = [Argument(1), Simple(CilOperation.ConvertInt32), Simple(CilOperation.Nop)],
            HighestBase = [Argument(1), Simple(CilOperation.ConvertInt32), new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Simple(CilOperation.Subtract)],
            LowestBase = [Local(0), new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Simple(CilOperation.Add)],
            Failure = [Argument(1), new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), Simple(CilOperation.CompareLessThanSigned),
                Argument(1), new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(9)), Simple(CilOperation.CompareGreaterThanSigned)],
        };

        Assert.Single(Plan(shape with { Range = range }));
    }

    // The same index found twice is marked once, by the first.
    [Fact]
    public void MarksAnIndexOnce()
    {
        var shape = Shape.Of(Loop());
        var tests = new Tests();

        var plan = Plan(shape, [shape.Access, shape.Access with { Offset = 9 }], tests: tests);

        var run = Assert.Single(Assert.Single(tests.Written).Runs);
        Assert.Equal((0, 0), (run.MinOffset, run.MaxOffset));
        Assert.Single(Assert.Single(plan).Value.Marks);
    }

    // for (i = 0; i < n; i++) for (j = 5; j < n; j++) a[j]: the inner loop's range is the same on every entry, so the
    // outer loop's test covers it, with j's start for its value on entry; the inner loop is planned on its own too.
    [Fact]
    public void ALoopHeldRidesAlongWithItsStart()
    {
        var nest = NestShape.Of(Nest());
        var tests = new Tests();

        var plan = Plan(nest, tests: tests);

        Assert.Equal([nest.Outer.Head, nest.Inner.Head], plan.Keys.Order());
        Assert.Equal(new int?[] { 5, null }, tests.Written.Select(static written => written.Initial));
        Assert.Equal([nest.Access.IndexEnd], plan[nest.Outer.Head].Marks.Keys);
        Assert.Equal([nest.Access.IndexEnd], plan[nest.Inner.Head].Marks.Keys);
    }

    // The outer loop's own accesses and those of a loop riding along are or-ed into one test, as deep as the deeper of
    // the first and one more than the second.
    [Fact]
    public void OrsTheOuterLoopsTestWithTheOnesRidingAlong()
    {
        var code = Nest(outerAccess: true);
        var nest = NestShape.Of(code);

        var plan = Plan(nest, [nest.Access, Shape.AccessAt(code, 1) with { Counter = 0 }]);

        Assert.Equal(["LoadInt32 1", "LoadInt32 2", "BitwiseOr"], Text(plan[nest.Outer.Head].Failure));
        Assert.Equal(4, plan[nest.Outer.Head].Stack);
    }

    public static TheoryData<string> Grounded() =>
    [
        "other entries", "no start", "start of another local", "start of no constant", "a branch to the store", "a branch to the jump",
        "counter stored before the start", "counter stored after the start", "counter stored after the update",
        "bound stored by the outer loop", "start at the method's first instruction",
    ];

    [Theory]
    [MemberData(nameof(Grounded))]
    public void ALoopHeldStaysOutOfTheOuterTestWhereItsRangeCanChange(string why)
    {
        var code = why switch
        {
            "no start" => Nest(start: b => b.Op(CilOperation.Nop).Op(CilOperation.Nop)),
            "start of another local" => Nest(start: b => b.Op(CilOperation.LoadInt32, 5).Local(CilOperation.StoreLocal, 0)),
            "start of no constant" => Nest(start: b => b.Local(CilOperation.LoadArgument, 1).Local(CilOperation.StoreLocal, 2)),
            "a branch to the store" => Nest(outerBranch: "store"),
            "a branch to the jump" => Nest(outerBranch: "jump"),
            "counter stored before the start" => Nest(beforeStart: b => b.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 2)),
            "counter stored after the start" => Nest(innerBody: b => b.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 2)),
            "counter stored after the update" => Nest(afterInner: b => b.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 2)),
            "bound stored by the outer loop" => Nest(afterInner: b => b.Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreArgument, 1)),
            "start at the method's first instruction" => Nest(firstInstruction: true),
            _ => Nest(),
        };
        var nest = NestShape.Of(code);
        if (why == "other entries") nest = nest with { Inner = nest.Inner with { OnlyJump = false } };
        var tests = new Tests();

        var plan = Plan(nest, tests: tests);

        Assert.True(!plan.ContainsKey(nest.Outer.Head), why);
        Assert.True(tests.Written.All(static written => written.Initial is null), why);
    }

    [Fact]
    public void RejectsMissingInput()
    {
        var origins = new StackValueOriginAnalysis();
        var finder = new Accesses([]);
        var bounds = new Proves([]);
        var conditions = new Conditions([]);
        var tests = new Tests();
        var marks = new Marks();
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(null!, finder, bounds, conditions, tests, marks, new AddressTakenVariableFinder(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(origins, null!, bounds, conditions, tests, marks, new AddressTakenVariableFinder(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(origins, finder, null!, conditions, tests, marks, new AddressTakenVariableFinder(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(origins, finder, bounds, null!, tests, marks, new AddressTakenVariableFinder(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(origins, finder, bounds, conditions, null!, marks, new AddressTakenVariableFinder(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(origins, finder, bounds, conditions, tests, null!, new AddressTakenVariableFinder(), new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(origins, finder, bounds, conditions, tests, marks, null!, new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new LoopElementRangePlanner(origins, finder, bounds, conditions, tests, marks, new AddressTakenVariableFinder(), null!));
        var planner = new LoopElementRangePlanner(origins, finder, bounds, conditions, tests, marks, new AddressTakenVariableFinder(), new BranchTargetFinder());
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, []));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Validate(Body(Loop())), null!));
    }

    // A loop's parts, read from its code: the jump before its head, the branch back the jump's target leads to, its
    // counter rising by one just before the condition (four instructions) and read below n, and its first access.
    private sealed record Shape(ImmutableArray<CilInstruction> Code, CountedLoopSpan Loop, ByRefLoopCondition Range, CountedElementAccess Access)
    {
        public static Shape Of(ImmutableArray<CilInstruction> code)
        {
            var jump = code.IndexOf(code.First(static instruction => instruction.Operation == CilOperation.Branch));
            var loop = Span(code, jump, counter: 0, out var range);
            return new(code, loop, range, AccessAt(code, 0));
        }

        // The nth element access: `ld array; ldloc counter; ldelem`.
        public static CountedElementAccess AccessAt(ImmutableArray<CilInstruction> code, int nth)
        {
            var access = code.Select((instruction, index) => (instruction, index))
                .Where(static entry => entry.instruction.Operation == CilOperation.LoadArrayElement).ElementAt(nth).index;
            return new(access, access - 2, access - 1, access - 1, ((CilOperand.Index)code[access - 1].Operand).Value, 0, IntType);
        }
    }

    private sealed record NestShape(
        ImmutableArray<CilInstruction> Code, CountedLoopSpan Outer, ByRefLoopCondition OuterRange, CountedLoopSpan Inner,
        ByRefLoopCondition InnerRange, CountedElementAccess Access)
    {
        public static NestShape Of(ImmutableArray<CilInstruction> code)
        {
            var jumps = code.Select((instruction, index) => (instruction, index))
                .Where(static entry => entry.instruction.Operation == CilOperation.Branch).Select(static entry => entry.index).ToArray();
            var outer = Span(code, jumps[0], counter: 0, out var outerRange);
            var inner = Span(code, jumps[1], counter: 2, out var innerRange);
            return new(code, outer, outerRange, inner, innerRange, Shape.AccessAt(code, 0));
        }
    }

    private static CountedLoopSpan Span(ImmutableArray<CilInstruction> code, int jump, int counter, out ByRefLoopCondition range)
    {
        var condition = code.IndexOf(code.First(instruction => instruction.Offset == ((CilOperand.BranchTarget)code[jump].Operand).Offset));
        range = new ByRefLoopCondition(counter, condition - 4, condition - 1, jump + 1, condition - 4, [Argument(1)], [Local(counter)], 0,
            [Argument(1)], -1, []);
        return new(jump + 1, condition, condition + 2, true);
    }

    // i = 0; goto condition; head: a[i]; [body]; i = i + 1; condition: if (i < n) goto head; return.
    private static ImmutableArray<CilInstruction> Loop(Func<CilBuilder, CilBuilder>? prologue = null, Func<CilBuilder, CilBuilder>? body = null)
    {
        var code = new CilBuilder();
        prologue?.Invoke(code);
        code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "condition").Label("head");
        Read(code, 0);
        body?.Invoke(code);
        return code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("condition").Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfLessThanSigned, "head").Return().Build();
    }

    // i = 0; goto outer; o: [before]; j = 5 (the store labeled); goto inner; h: a[j]; [inner body]; j++; inner: if (j < n) goto h; [after];
    // [a[i]]; i++; outer: if (i < n) goto o. The first instruction variant starts with the outer jump and the inner one
    // right after it, so the inner loop has no room for a start.
    private static ImmutableArray<CilInstruction> Nest(
        Func<CilBuilder, CilBuilder>? start = null, Func<CilBuilder, CilBuilder>? beforeStart = null, Func<CilBuilder, CilBuilder>? innerBody = null,
        Func<CilBuilder, CilBuilder>? afterInner = null, string? outerBranch = null, bool outerAccess = false, bool firstInstruction = false)
    {
        var code = new CilBuilder();
        if (!firstInstruction) code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0);
        code.Branch(CilOperation.Branch, "outer").Label("o");
        beforeStart?.Invoke(code);
        code.Label("start");
        if (start is not null) start(code);
        else if (!firstInstruction) code.Op(CilOperation.LoadInt32, 5).Label("store").Local(CilOperation.StoreLocal, 2);
        code.Label("jump").Branch(CilOperation.Branch, "inner").Label("h");
        Read(code, 2);
        innerBody?.Invoke(code);
        code.Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 2)
            .Label("inner").Local(CilOperation.LoadLocal, 2).Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfLessThanSigned, "h");
        afterInner?.Invoke(code);
        // A branch to the store carries a value for it, as the start's constant does.
        if (outerBranch == "store") code.Op(CilOperation.LoadInt32, 7).Local(CilOperation.LoadLocal, 0).Branch(CilOperation.BranchIfTrue, "store").Op(CilOperation.Pop);
        else if (outerBranch is not null) code.Local(CilOperation.LoadLocal, 0).Branch(CilOperation.BranchIfTrue, outerBranch);
        if (outerAccess) Read(code, 0);
        return code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Label("outer").Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfLessThanSigned, "o").Return().Build();
    }

    // a[counter] (or the local array's); pop.
    private static CilBuilder Read(CilBuilder code, int counter, bool local = false) =>
        code.Local(local ? CilOperation.LoadLocal : CilOperation.LoadArgument, local ? 1 : 0).Local(CilOperation.LoadLocal, counter)
            .Op(CilOperation.LoadArrayElement, Element).Op(CilOperation.Pop);

    private static IReadOnlyDictionary<int, LoopElementRanges> Plan(
        Shape shape, CountedElementAccess[]? found = null, int[]? proven = null, Dictionary<int, ByRefLoopCondition>? conditions = null,
        Tests? tests = null, CountedLoopSpan[]? loops = null) =>
        Planner(found ?? [shape.Access], proven, conditions ?? new() { [shape.Loop.Head] = shape.Range }, tests)
            .Plan(Validate(Body(shape.Code)), loops ?? [shape.Loop]);

    private static IReadOnlyDictionary<int, LoopElementRanges> Plan(NestShape nest, CountedElementAccess[]? found = null, Tests? tests = null) =>
        Planner(found ?? [nest.Access], null, new() { [nest.Outer.Head] = nest.OuterRange, [nest.Inner.Head] = nest.InnerRange }, tests)
            .Plan(Validate(Body(nest.Code)), [nest.Inner, nest.Outer]);

    private static LoopElementRangePlanner Planner(
        CountedElementAccess[] found, int[]? proven, Dictionary<int, ByRefLoopCondition> conditions, Tests? tests) =>
        new(new StackValueOriginAnalysis(), new Accesses(found), new Proves(proven ?? []), new Conditions(conditions), tests ?? new Tests(),
            new Marks(), new AddressTakenVariableFinder(), new BranchTargetFinder());

    private static CilInstruction Local(int index) => new(0, 1, CilOperation.LoadLocal, new CilOperand.Index(index));

    private static CilInstruction Argument(int index) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Simple(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static string[] Text(ImmutableArray<CilInstruction> instructions) =>
        [.. instructions.Select(static instruction => instruction.Operand switch
        {
            CilOperand.Index { Value: var index } => $"{instruction.Operation} {index}",
            CilOperand.ConstantI4 { Value: var value } => $"{instruction.Operation} {value}",
            _ => $"{instruction.Operation}",
        })];

    private sealed class Accesses(CountedElementAccess[] found) : ICountedElementAccessFinder
    {
        public ImmutableArray<CountedElementAccess> Find(ValidatedControlFlowGraph controlFlow, StackValueOrigins values) => [.. found];
    }

    private sealed class Proves(int[] offsets) : IArrayBoundsCheckEliminationPlanner
    {
        public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow) => [.. offsets];
    }

    private sealed class Conditions(Dictionary<int, ByRefLoopCondition> byHead) : IByRefLoopConditionReader
    {
        public ByRefLoopCondition? Read(ByRefLoop loop) => byHead.GetValueOrDefault(loop.Head);
    }

    // Each test pushes its number, as deep as its number plus one.
    private sealed class Tests : IElementRangeTestWriter
    {
        public List<(ByRefLoopCondition Range, int? Initial, IReadOnlyList<ElementRun> Runs)> Written { get; } = [];

        public ElementRangeTest Write(ByRefLoopCondition range, int? initial, IReadOnlyList<ElementRun> runs)
        {
            Written.Add((range, initial, runs));
            return new([new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(Written.Count))], Written.Count + 1);
        }
    }

    // The array again, then a nop.
    private sealed class Marks : IElementIndexMarker
    {
        public ImmutableArray<CilInstruction> Mark(CilInstruction arrayLoad, CliTypeIdentity element) => [arrayLoad, Simple(CilOperation.Nop)];
    }
}
