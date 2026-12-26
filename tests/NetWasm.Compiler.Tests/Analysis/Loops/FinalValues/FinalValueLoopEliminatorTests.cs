// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FinalValues;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops.FinalValues;

// A counted loop that only adds up becomes the values it leaves: rising and falling, with signed, unsigned and unequal
// tests, from constants and arguments, whatever it adds and whichever of its values are read after it. The method then
// returns what it returned before, for bounds on either side of the start and where the sums wrap. Every other loop stays.
public sealed class FinalValueLoopEliminatorTests
{
    private static readonly int[] Values = [int.MinValue, -3000, -3, -1, 0, 1, 2, 3, 10, 3000, int.MaxValue];

    public static TheoryData<string> SummedShapes() =>
    [
        "sum", "sum and counter", "counter alone", "two sums", "counter never read", "constant step", "argument step", "negated counter",
        "scaled counter", "sum of a copy", "duplicate and pop", "constant on the left", "sum that starts elsewhere", "constant start",
        "argument start", "unsigned", "not equal", "falling", "falling unsigned", "falling to zero", "constant bound", "argument sum",
        "loop inside a loop", "two loops",
    ];

    [Theory]
    [MemberData(nameof(SummedShapes))]
    public void LoopBecomesItsFinalValues(string shape)
    {
        var body = Shape(shape);

        var rewritten = Eliminator().Rewrite(body);

        Assert.Equal(shape == "loop inside a loop", SummingLoops.Loops(rewritten));
        Assert.True(rewritten.Instructions.Length != body.Instructions.Length);
        Assert.Equal(body.Locals.Length + LoopFinalValueWriter.LocalCount, rewritten.Locals.Length);
        Assert.Equal(rewritten.Locals.Length, rewritten.LocalSignatureTypes.Length);
        LoopFixture.Method(rewritten);
        foreach (var first in Bounds(shape))
        {
            foreach (var second in Values.Where(value => Near(shape, first, value)))
            {
                Assert.Equal(SummingLoops.Run(body, first, second), SummingLoops.Run(rewritten, first, second));
            }
        }
    }

    public static TheoryData<string> KeptShapes() =>
    [
        "no loop", "inclusive test", "step of two", "step away from the bound", "checked add", "product of counters", "fibonacci",
        "conditional sum", "bound that moves", "address of the sum", "two ways out", "value from the last iteration",
        "test at the bottom", "test at the bottom of two blocks", "header that chooses inside", "bound on the left",
        "computed bound", "counter it never moves", "shift by the counter", "shift past 31", "division", "bound with a remainder",
    ];

    [Theory]
    [MemberData(nameof(KeptShapes))]
    public void OtherLoopStays(string shape)
    {
        var body = Shape(shape);

        Assert.Same(body, Eliminator().Rewrite(body));
    }

    [Fact]
    public void WhatTheDeadLoopEliminatorLeavesIsRead()
    {
        var left = Shape("no loop");

        Assert.Same(left, Eliminator(new Replacing(left)).Rewrite(Shape("sum")));
    }

    [Fact]
    public void MethodWithAProtectedRegionStays()
    {
        var body = Shape("sum");
        body = body with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] };

        Assert.Same(body, Eliminator().Rewrite(body));
    }

    [Fact]
    public void IrreducibleMethodStays()
    {
        // Both blocks of the cycle are entered from outside it.
        var body = LoopFixture.Body(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "second")
            .Label("first").Op(CilOperation.Nop).Label("second").Local(CilOperation.LoadArgument, 1)
            .Branch(CilOperation.BranchIfTrue, "first").Op(CilOperation.LoadInt32, 0).Return());

        Assert.Same(body, Eliminator().Rewrite(body));
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>(() => Eliminator().Rewrite(null!));
        for (var missing = 0; missing < 12; missing++)
        {
            Assert.Throws<ArgumentNullException>(() => Eliminator(new Replacing(null), missing));
        }
    }

    // The counts a loop can run while the test interprets it: an unequal test counts up from below the bound.
    private static IEnumerable<int> Bounds(string shape) => shape switch
    {
        "not equal" => [0, 1, 7, 3000],
        "falling unsigned" => [-1, 0, 1, 3, 10, 3000],
        _ => Values.Where(static value => value is not (int.MinValue or int.MaxValue)),
    };

    // Whether the loop's other argument leaves it few enough iterations to interpret.
    private static bool Near(string shape, int first, int second) => shape switch
    {
        "argument start" => (long)first - second <= 6000,
        "constant bound" => second >= -3000,
        _ => true,
    };

    private static CilMethodBody Shape(string shape)
    {
        void Return(CilBuilder code) => SummingLoops.Load(code, 1);
        void Argument(CilBuilder code) => code.Local(CilOperation.LoadArgument, 0);
        void Zero(CilBuilder code) => SummingLoops.Constant(code, 0);
        void AddToSum(CilBuilder code, Action<CilBuilder> value, CilOperation operation = CilOperation.Add)
        {
            SummingLoops.Load(code, 1);
            value(code);
            code.Op(operation).Local(CilOperation.StoreLocal, 1);
        }

        return shape switch
        {
            "sum" => SummingLoops.Rising(SummingLoops.Sum, Return),
            "sum and counter" => SummingLoops.Rising(SummingLoops.Sum, code => code.Local(CilOperation.LoadLocal, 1)
                .Op(CilOperation.LoadInt32, 1000).Op(CilOperation.Multiply).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add)),
            "counter alone" => SummingLoops.Rising(static code => code.Op(CilOperation.Nop), static code => SummingLoops.Load(code, 0)),
            "two sums" => SummingLoops.Rising(static code =>
            {
                SummingLoops.Sum(code);
                SummingLoops.Sum(code, 2);
                SummingLoops.Sum(code, 2);
            }, static code => code.Local(CilOperation.LoadLocal, 1).Op(CilOperation.LoadInt32, 7).Op(CilOperation.Multiply)
                .Local(CilOperation.LoadLocal, 2).Op(CilOperation.Add)),
            "counter never read" => SummingLoops.Rising(code => AddToSum(code, static value => SummingLoops.Constant(value, 1)), Return),
            "constant step" => SummingLoops.Rising(code => AddToSum(code, static value => SummingLoops.Constant(value, 5), CilOperation.Subtract), Return),
            "argument step" => SummingLoops.Rising(code => AddToSum(code, static value => value.Local(CilOperation.LoadArgument, 1)
                .Op(CilOperation.LoadInt32, 3).Op(CilOperation.Multiply).Local(CilOperation.LoadLocal, 3).Op(CilOperation.Subtract)
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add)), Return),
            "negated counter" => SummingLoops.Rising(code => AddToSum(code, static value => value.Local(CilOperation.LoadLocal, 0)
                .Op(CilOperation.Negate)), Return),
            "scaled counter" => SummingLoops.Rising(code => AddToSum(code, static value => value.Local(CilOperation.LoadLocal, 0)
                .Op(CilOperation.LoadInt32, 3).Op(CilOperation.ShiftLeft)), Return),
            "sum of a copy" => SummingLoops.Rising(static code => code.Local(CilOperation.LoadLocal, 0).Local(CilOperation.StoreLocal, 2)
                .Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 3)
                .Local(CilOperation.LoadLocal, 3).Local(CilOperation.StoreLocal, 1), Return),
            "duplicate and pop" => SummingLoops.Rising(code => AddToSum(code, static value => value.Local(CilOperation.LoadLocal, 0)
                .Op(CilOperation.Duplicate).Op(CilOperation.Pop)), Return),
            "constant on the left" => SummingLoops.Rising(code => AddToSum(code, static value => value.Op(CilOperation.LoadInt32, 5)
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Multiply)), Return),
            "sum that starts elsewhere" => SummingLoops.Counted(static code => code.Local(CilOperation.LoadArgument, 1)
                .Local(CilOperation.StoreLocal, 1).Op(CilOperation.LoadInt32, 0), 1, Argument, CilOperation.BranchIfLessThanSigned,
                SummingLoops.Sum, Return),
            "constant start" => SummingLoops.Counted(static code => SummingLoops.Constant(code, 3), 1, Argument,
                CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "argument start" => SummingLoops.Counted(static code => code.Local(CilOperation.LoadArgument, 1), 1, Argument,
                CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "unsigned" => SummingLoops.Counted(static code => SummingLoops.Constant(code, -5), 1, static code => SummingLoops.Constant(code, -1),
                CilOperation.BranchIfLessThanUnsigned, SummingLoops.Sum, Return),
            "not equal" => SummingLoops.Counted(static code => SummingLoops.Constant(code, -2), 1, Argument, CilOperation.BranchIfNotEqual,
                SummingLoops.Sum, code => code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Subtract)),
            "falling" => SummingLoops.Counted(static code => SummingLoops.Constant(code, 9), -1, Argument, CilOperation.BranchIfGreaterThanSigned,
                SummingLoops.Sum, code => code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0).Op(CilOperation.Subtract)),
            "falling unsigned" => SummingLoops.Counted(static code => SummingLoops.Constant(code, 3001), -1, Argument,
                CilOperation.BranchIfGreaterThanUnsigned, SummingLoops.Sum, Return),
            "falling to zero" => FallingToZero(),
            "constant bound" => SummingLoops.Counted(static code => code.Local(CilOperation.LoadArgument, 1), 1,
                static code => SummingLoops.Constant(code, 100), CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "argument sum" => SummingLoops.Rising(static code => code.Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadLocal, 0)
                .Op(CilOperation.Add).Local(CilOperation.StoreArgument, 1), static code => code.Local(CilOperation.LoadArgument, 1)),
            "loop inside a loop" => LoopFixture.Body(new CilBuilder().Loop(2, static outer => outer.Op(CilOperation.LoadInt32, 0)
                .Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "test").Label("start").Local(CilOperation.LoadLocal, 1)
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 0)
                .Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0).Label("test")
                .Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfLessThanSigned, "start"))
                .Local(CilOperation.LoadLocal, 1).Return()),
            "two loops" => LoopFixture.Body(new CilBuilder().Loop(0, SumOf).Loop(2, SumOf).Local(CilOperation.LoadLocal, 1).Return()),
            "no loop" => LoopFixture.Body(new CilBuilder().Local(CilOperation.LoadArgument, 0).Return()),
            "inclusive test" => SummingLoops.Counted(Zero, 1, Argument, CilOperation.BranchIfLessThanOrEqualSigned, SummingLoops.Sum, Return),
            "step of two" => SummingLoops.Counted(Zero, 2, Argument, CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "step away from the bound" => SummingLoops.Counted(Zero, -1, Argument, CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "checked add" => SummingLoops.Rising(code => AddToSum(code, static value => SummingLoops.Load(value, 0), CilOperation.AddChecked), Return),
            "product of counters" => SummingLoops.Rising(code => AddToSum(code, static value => value.Local(CilOperation.LoadLocal, 0)
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Multiply)), Return),
            "fibonacci" => SummingLoops.Rising(static code => code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 2)
                .Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 2), Return),
            "conditional sum" => SummingLoops.Rising(static code =>
            {
                code.Local(CilOperation.LoadLocal, 0).Branch(CilOperation.BranchIfTrue, "skip");
                SummingLoops.Sum(code);
                code.Label("skip").Op(CilOperation.Nop);
            }, Return),
            "bound that moves" => SummingLoops.Rising(static code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1)
                .Op(CilOperation.Subtract).Local(CilOperation.StoreArgument, 0), static code => SummingLoops.Load(code, 0)),
            "address of the sum" => SummingLoops.Counted(static code => code.Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop)
                .Op(CilOperation.LoadInt32, 0), 1, Argument, CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "two ways out" => SummingLoops.Rising(static code =>
            {
                SummingLoops.Sum(code);
                code.Local(CilOperation.LoadLocal, 1).Branch(CilOperation.BranchIfTrue, "out");
            }, static code => code.Op(CilOperation.LoadInt32, 1).Return().Label("out").Op(CilOperation.LoadInt32, 2)),
            "value from the last iteration" => SummingLoops.Rising(static code => code.Local(CilOperation.LoadLocal, 0)
                .Local(CilOperation.StoreLocal, 1), Return),
            "test at the bottom" => LoopFixture.Body(Bottom(new CilBuilder().Label("start"))),
            "test at the bottom of two blocks" => LoopFixture.Body(Bottom(new CilBuilder().Label("start").Op(CilOperation.Nop)
                .Branch(CilOperation.Branch, "next").Label("next"))),
            "header that chooses inside" => LoopFixture.Body(Bottom(new CilBuilder().Label("start").Local(CilOperation.LoadLocal, 0)
                .Branch(CilOperation.BranchIfTrue, "next").Op(CilOperation.Nop).Label("next"))),
            "bound on the left" => LoopFixture.Body(Headed(static code => code.Local(CilOperation.LoadArgument, 0)
                .Local(CilOperation.LoadLocal, 0).Branch(CilOperation.BranchIfLessThanOrEqualSigned, "out"))),
            "computed bound" => SummingLoops.Counted(Zero, 1, static code => code.Local(CilOperation.LoadArgument, 0)
                .Local(CilOperation.LoadArgument, 1).Op(CilOperation.CompareLessThanSigned), CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "bound with a remainder" => SummingLoops.Counted(Zero, 1, static code => code.Local(CilOperation.LoadArgument, 0)
                .Op(CilOperation.LoadInt32, 7).Op(CilOperation.Remainder), CilOperation.BranchIfLessThanSigned, SummingLoops.Sum, Return),
            "counter it never moves" => LoopFixture.Body(Headed(static code => code.Local(CilOperation.LoadLocal, 3)
                .Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfEqual, "out"))),
            "shift by the counter" => SummingLoops.Rising(code => AddToSum(code, static value => value.Op(CilOperation.LoadInt32, 1)
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.ShiftLeft)), Return),
            "shift past 31" => SummingLoops.Rising(code => AddToSum(code, static value => value.Local(CilOperation.LoadLocal, 0)
                .Op(CilOperation.LoadInt32, 32).Op(CilOperation.ShiftLeft)), Return),
            "division" => SummingLoops.Rising(code => AddToSum(code, static value => value.Local(CilOperation.LoadArgument, 1)
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Divide)), Return),
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };
    }

    // From the label start: sum += counter; counter++; while (counter < argument 0) goto start; return sum.
    private static CilBuilder Bottom(CilBuilder code)
    {
        SummingLoops.Sum(code);
        return code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfLessThanSigned, "start")
            .Local(CilOperation.LoadLocal, 1).Return();
    }

    // while (true) { if (leaves) goto out; sum += counter; counter++; } out: return sum.
    private static CilBuilder Headed(Func<CilBuilder, CilBuilder> leaves)
    {
        var code = leaves(new CilBuilder().Label("start"));
        SummingLoops.Sum(code);
        return code.Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Branch(CilOperation.Branch, "start").Label("out").Local(CilOperation.LoadLocal, 1).Return();
    }

    private static CilBuilder SumOf(CilBuilder code) => code.Local(CilOperation.LoadLocal, 1).Local(CilOperation.LoadLocal, 0)
        .Op(CilOperation.Add).Local(CilOperation.LoadLocal, 2).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 1);

    // counter = 12; while (counter != 0) { sum += counter; counter--; }, tested with brtrue.
    private static CilMethodBody FallingToZero() => LoopFixture.Body(new CilBuilder().Op(CilOperation.LoadInt32, 12)
        .Local(CilOperation.StoreLocal, 0).Branch(CilOperation.Branch, "test").Label("start").Local(CilOperation.LoadLocal, 1)
        .Local(CilOperation.LoadLocal, 0).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocal, 0)
        .Op(CilOperation.LoadInt32, 1).Op(CilOperation.Subtract).Local(CilOperation.StoreLocal, 0).Label("test")
        .Local(CilOperation.LoadLocal, 0).Branch(CilOperation.BranchIfTrue, "start").Local(CilOperation.LoadLocal, 1).Return());

    private static FinalValueLoopEliminator Eliminator(IDeadLoopEliminator? deadLoops = null, int? missing = null)
    {
        T Part<T>(int index, T part) where T : class => index == missing ? null! : part;
        var program = new LoopFixture.Program();
        var slots = new SlotAccessReader();
        return new(Part(0, deadLoops ?? new Replacing(null)), Part(1, new ControlFlowGraphBuilderFactory().Create()),
            Part(2, new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)),
            Part(3, new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())), Part(4, new LoopNestForestBuilder()),
            Part(5, new LoopMethodBuilder()), Part(6, new UniqueExitBlockFinder()), Part(7, slots),
            Part(8, new CilSlotLivenessAnalyzer(slots)),
            Part(9, new LoopIterationReader(slots, new SlotDeclaredTypeReader(new ArgumentTypeReader()))),
            Part(10, new LoopFinalValuePlanner(new LoopExitTestReader(new OperandPairReader(new IntegerConstantReader())), slots,
                new LoopEntryConstantReader(slots))),
            Part(11, new LoopFinalValueWriter()));
    }

    // Answers with the given body, or the one it is given.
    private sealed class Replacing(CilMethodBody? replacement) : IDeadLoopEliminator
    {
        public CilMethodBody Rewrite(CilMethodBody body) => replacement ?? body;
    }
}
