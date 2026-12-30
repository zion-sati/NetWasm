// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The next-index loop normalizer over in-memory bodies: `next = i + c; if (next >= bound) leave; i = next; br head`,
// entered at that test by a jump just before the head, becomes `i = i + c; if (i < bound) br head`, entered at the test
// with the counter stepped, and shapes it cannot prove keep their loop as it is. EnumeratorLoopDifferentialTests holds
// what the loops compute against desktop .NET.
public sealed class NextIndexLoopNormalizerTests
{
    private const int Counter = 0;
    private const int NextValue = 1;
    private const int BoundLocal = 2;
    private const int Sum = 3;

    private static readonly AssemblyIdentity Assembly = new("NextIndexLoopNormalizerUnitTests");
    private static readonly MethodDefinitionModel Owner =
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.I4), 0);

    // i = -1; sum = 0; br test; head: sum += i; test: next = i + 1; if (next >= bound) goto exit; i = next; br head;
    // exit: return sum.
    private static (CilOperation, CilOperand)[] Base() =>
    [
        Constant(-1), Store(Counter), // 0, 1
        Constant(0), Store(Sum), // 2, 3
        Jump(CilOperation.Branch, 9), // 4: the entry
        Load(Sum), Load(Counter), Simple(CilOperation.Add), Store(Sum), // 5-8: the head
        Load(Counter), Constant(1), Simple(CilOperation.Add), Store(NextValue), // 9-12: the test
        Load(NextValue), Load(BoundLocal), Jump(CilOperation.BranchIfGreaterThanOrEqualSigned, 19), // 13-15
        Load(NextValue), Store(Counter), Jump(CilOperation.Branch, 5), // 16-18
        Load(Sum), Simple(CilOperation.Return), // 19, 20: the exit
    ];

    [Fact]
    public void AnEnumeratorsLoopCountsAsACountedLoopEnteredAtItsTest()
    {
        var normalized = Normalizer().Rewrite(Body(Base()));

        // The constant start is stepped in place, the test reads the stepped counter, and the way out falls through.
        Assert.Equal(
        [
            "LoadInt32 0", "StoreLocal 0", "LoadInt32 0", "StoreLocal 3", "Branch -> 13",
            "LoadLocal 3", "LoadLocal 0", "Add", "StoreLocal 3",
            "LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0",
            "LoadLocal 0", "LoadLocal 2", "BranchIfLessThanSigned -> 5",
            "LoadLocal 3", "Return",
        ], Text(normalized));
        Assert.True(normalized.MaxStack >= 2);
    }

    // Read after the loop, the counter steps back on the way out past the test, to the value it had there.
    [Fact]
    public void ACounterReadAfterTheLoopStepsBackOnTheWayOut()
    {
        var code = Base();
        code[19] = Load(Counter);

        Assert.Equal(
        [
            "LoadLocal 0", "LoadLocal 2", "BranchIfLessThanSigned -> 5",
            "LoadLocal 0", "LoadInt32 1", "Subtract", "StoreLocal 0",
            "LoadLocal 0", "Return",
        ], Text(Normalizer().Rewrite(Body(code)))[13..]);
    }

    // A counter started from anything but a constant steps before the entry's jump; so does a native int counter, whose
    // step is widened.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACounterWithoutAConstantStartStepsBeforeTheJump(bool native)
    {
        var code = Base();
        code[0] = (CilOperation.LoadArgument, new CilOperand.Index(0));
        (CilOperation, CilOperand)[] widened = native
            ? [.. code[..11], Simple(CilOperation.ConvertNativeInt), .. code[11..]]
            : code;
        // The widened step moves every branch past it by one.
        if (native) Retarget(widened, from: 11);
        var kind = native ? CliValueKind.NativeInt : CliValueKind.I4;

        var text = Text(Normalizer().Rewrite(Body(widened, kind)));

        string[] step = native
            ? ["LoadLocal 0", "LoadInt32 1", "ConvertNativeInt", "Add", "StoreLocal 0"]
            : ["LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0"];
        Assert.Equal(["LoadArgument 0", "StoreLocal 0", "LoadInt32 0", "StoreLocal 3", .. step], text[..(4 + step.Length)]);
        Assert.StartsWith("Branch -> ", text[4 + step.Length], StringComparison.Ordinal);
    }

    // A counter stepping by more than one starts its constant that much further on.
    [Fact]
    public void AConstantStartStepsByTheCountersStep()
    {
        var code = Base();
        code[0] = Constant(-2);
        code[10] = Constant(2);

        var text = Text(Normalizer().Rewrite(Body(code)));

        Assert.Equal("LoadInt32 0", text[0]);
        Assert.Equal(["LoadLocal 0", "LoadInt32 2", "Add", "StoreLocal 0"], text[9..13]);
    }

    // A way out that does not follow the loop keeps its jump.
    [Fact]
    public void AWayOutElsewhereKeepsItsJump()
    {
        var code = Base();
        code[15] = Jump(CilOperation.BranchIfGreaterThanOrEqualSigned, 20);

        var text = Text(Normalizer().Rewrite(Body(code)));

        Assert.Equal(["BranchIfLessThanSigned -> 5", "Branch -> 18", "LoadLocal 3", "Return"], text[15..]);
    }

    public static TheoryData<string> Unproven() =>
    [
        "the next value read elsewhere", "the next value stored elsewhere", "a bound reading the counter",
        "a bound that branches", "an empty bound", "a bound pushing two values",
        "a bound reading a field of nothing", "a test without a way out", "a test branching back", "a conditional back edge",
        "a back edge to the first instruction", "a forward jump", "no jump before the head", "a jump past the test",
        "another way into the test", "a jump into the test", "the counter's address taken", "a step of 0", "a step subtracted",
        "a long counter", "a native counter stepped by an int", "a test reading another local", "the next value in the counter",
        "a different next value restored", "another value restored", "more after the restore",
        "the counter read after a protected test", "the next value of another kind", "a test too long",
        "the next value addressed", "a step that is not a constant", "a way out into the loop",
        "a test of another value", "a test of the next value's address", "a filter starting in the test",
        "the test entered from after the loop",
    ];

    [Theory]
    [MemberData(nameof(Unproven))]
    public void ALoopItCannotProveStaysAsItIs(string shape)
    {
        var code = Base();
        var locals = ImmutableArray.Create(CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.I8);
        ImmutableArray<CilExceptionRegion> regions = [];
        switch (shape)
        {
            case "the next value read elsewhere": code[19] = Load(NextValue); break;
            case "the next value stored elsewhere": code[3] = Store(NextValue); break;
            case "a bound reading the counter": code[14] = Load(Counter); break;
            case "a bound that branches": code[14] = Jump(CilOperation.Branch, 19); break;
            case "an empty bound": code[13] = Simple(CilOperation.Nop); code[14] = Load(NextValue); break;
            case "a bound pushing two values": code = [.. code[..15], Load(BoundLocal), .. code[15..]]; Retarget(code, from: 15); break;
            case "a bound reading a field of nothing": code[14] = Simple(CilOperation.LoadField); break;
            case "a test without a way out":
                code[15] = Simple(CilOperation.Nop); code[16] = Simple(CilOperation.Nop); code[17] = Simple(CilOperation.Nop);
                code[19] = Load(NextValue);
                break;
            case "a test branching back": code[15] = Jump(CilOperation.BranchIfGreaterThanOrEqualSigned, 5); break;
            case "a conditional back edge": code[18] = Jump(CilOperation.BranchIfTrue, 5); break;
            case "a back edge to the first instruction": code[18] = Jump(CilOperation.Branch, 0); break;
            case "a forward jump": code[18] = Jump(CilOperation.Branch, 19); break;
            case "no jump before the head": code[4] = Simple(CilOperation.Nop); break;
            case "a jump past the test": code[4] = Jump(CilOperation.Branch, 19); break;
            case "another way into the test": code[2] = (CilOperation.LoadArgument, new CilOperand.Index(0)); code[3] = Jump(CilOperation.BranchIfTrue, 9); break;
            case "a jump into the test": code[2] = (CilOperation.LoadArgument, new CilOperand.Index(0)); code[3] = Jump(CilOperation.BranchIfTrue, 13); break;
            case "the counter's address taken": code[19] = (CilOperation.LoadLocalAddress, new CilOperand.Index(Counter)); break;
            case "a step of 0": code[10] = Constant(0); break;
            case "a step subtracted": code[11] = Simple(CilOperation.Subtract); break;
            case "a long counter": locals = locals.SetItem(Counter, CliValueKind.I8); break;
            case "a native counter stepped by an int": locals = locals.SetItem(Counter, CliValueKind.NativeInt).SetItem(NextValue, CliValueKind.NativeInt); break;
            case "a test reading another local": code[9] = Load(Sum); break;
            case "the next value in the counter": code[12] = Store(Counter); code[13] = Load(Counter); code[16] = Load(Counter); break;
            case "a different next value restored": code[16] = Load(Sum); code[19] = Load(NextValue); break;
            case "another value restored": code[17] = Store(Sum); break;
            case "more after the restore": code = [.. code[..18], Load(Sum), Simple(CilOperation.Pop), .. code[18..]]; Retarget(code, from: 18, by: 2); break;
            case "the counter read after a protected test":
                code[19] = Load(Counter);
                regions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 15, 19, 2, null, null)];
                break;
            case "the next value of another kind": locals = locals.SetItem(NextValue, CliValueKind.NativeInt); break;
            case "a test too long": code = [.. code[..13], .. Enumerable.Repeat(Simple(CilOperation.Nop), 40), .. code[13..]]; Retarget(code, from: 13, by: 40); break;
            case "the next value addressed": code[19] = (CilOperation.LoadLocalAddress, new CilOperand.Index(NextValue)); break;
            case "a step that is not a constant": code[10] = Load(Sum); break;
            case "a way out into the loop": code[15] = Jump(CilOperation.BranchIfGreaterThanOrEqualSigned, 16); break;
            case "a test of another value": code[13] = Load(Sum); break;
            case "a test of the next value's address": code[13] = (CilOperation.LoadLocalAddress, new CilOperand.Index(NextValue)); break;
            case "a filter starting in the test":
                regions = [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 4, 19, 2, null, 14)];
                break;
            case "the test entered from after the loop": code = [.. code, Jump(CilOperation.Branch, 9)]; break;
        }
        var body = Body(code) with { Locals = locals, ExceptionRegions = regions };

        Assert.Same(body, Normalizer().Rewrite(body));
    }

    // The start is stepped in place only when nothing between it and the jump touches the counter or joins the path, and
    // its step stays within int.
    [Theory]
    [InlineData("the counter read between")]
    [InlineData("a branch between")]
    [InlineData("a join between")]
    [InlineData("a start too far back")]
    [InlineData("a start past int")]
    [InlineData("the start a join")]
    [InlineData("no constant start")]
    public void AStartItCannotStepKeepsItsValueAndStepsBeforeTheJump(string shape)
    {
        var code = Base();
        switch (shape)
        {
            case "the counter read between": code[2] = Load(Counter); break;
            case "a branch between": code[2] = (CilOperation.LoadArgument, new CilOperand.Index(0)); code[3] = Jump(CilOperation.BranchIfTrue, 4); break;
            case "a join between": code = [Jump(CilOperation.Branch, 3), .. code]; Retarget(code, from: 0); code[0] = Jump(CilOperation.Branch, 3); break;
            case "a start too far back": code = [.. code[..2], .. Enumerable.Repeat(Simple(CilOperation.Nop), 20), .. code[2..]]; Retarget(code, from: 2, by: 20); break;
            case "a start past int": code[0] = Constant(int.MaxValue); break;
            case "the start a join": code = [Jump(CilOperation.Branch, 2), .. code]; Retarget(code, from: 0); code[0] = Jump(CilOperation.Branch, 2); break;
            case "no constant start": code[0] = Load(Sum); break;
        }

        var text = Text(Normalizer().Rewrite(Body(code)));

        // Past the first instruction, which is a join's jump in two of the shapes.
        var entry = Array.FindIndex(text, 1, static line => line.StartsWith("Branch -> ", StringComparison.Ordinal));
        Assert.Equal(["LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0"], text[(entry - 4)..entry]);
    }

    // A bound of any other locals, arguments, constants and their fields, lengths and conversions is read where it was.
    [Theory]
    [InlineData("an argument")]
    [InlineData("a field of a local's address")]
    [InlineData("a field of an argument's address")]
    [InlineData("a constant")]
    [InlineData("an array's length")]
    [InlineData("a converted local")]
    public void ABoundOfOtherValuesIsReadAtTheTest(string shape)
    {
        (CilOperation, CilOperand)[] bound = shape switch
        {
            "an argument" => [(CilOperation.LoadArgument, new CilOperand.Index(0))],
            "a field of a local's address" => [(CilOperation.LoadLocalAddress, new CilOperand.Index(BoundLocal)), Simple(CilOperation.LoadField)],
            "a field of an argument's address" => [(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), Simple(CilOperation.LoadFieldAddress), Simple(CilOperation.LoadField)],
            "a constant" => [Constant(100)],
            "an array's length" => [(CilOperation.LoadArgument, new CilOperand.Index(0)), Simple(CilOperation.LoadArrayLength), Simple(CilOperation.ConvertInt32)],
            _ => [Load(BoundLocal), Simple(CilOperation.ConvertNativeInt), Simple(CilOperation.ConvertInt32)],
        };
        var code = Base();
        code = [.. code[..14], .. bound, .. code[15..]];
        Retarget(code, from: 15, by: bound.Length - 1);

        var text = Text(Normalizer().Rewrite(Body(code)));

        Assert.Equal(["LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0", "LoadLocal 0"], text[9..14]);
        Assert.Equal("BranchIfLessThanSigned -> 5", text[14 + bound.Length]);
    }

    // A jump from the body to the test, as a continue makes, reaches the stepped counter's test.
    [Fact]
    public void AContinueReachesTheSteppedTest()
    {
        var code = Base();
        code = [.. code[..5], Load(Sum), Jump(CilOperation.BranchIfTrue, 9), .. code[5..]];
        Retarget(code, from: 6, by: 2);

        var text = Text(Normalizer().Rewrite(Body(code)));

        Assert.Equal("BranchIfTrue -> 11", text[6]);
        Assert.Equal(["LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0"], text[11..15]);
        Assert.Contains("BranchIfLessThanSigned -> 5", text);
    }

    // Two loops in a row, with counters of their own, are each rewritten.
    [Fact]
    public void EachLoopIsRewritten()
    {
        var first = Base()[..19];
        // The second loop counts with locals 4 and 5, its instructions 17 further on.
        var second = Base()[2..19].Select(static instruction => instruction is
        {
            Item1: CilOperation.LoadLocal or CilOperation.StoreLocal,
            Item2: CilOperand.Index { Value: var local },
        } && local is Counter or NextValue
            ? (instruction.Item1, new CilOperand.Index(local + 4))
            : instruction).ToArray();
        Retarget(second, from: 0, by: 17);
        (CilOperation, CilOperand)[] code = [.. first, .. second, Load(Sum), Simple(CilOperation.Return)];
        var body = Body(code) with { Locals = [.. Enumerable.Repeat(CliValueKind.I4, 6)] };

        var text = Text(Normalizer().Rewrite(body));

        Assert.Equal(["BranchIfLessThanSigned -> 5", "BranchIfLessThanSigned -> 23"],
            text.Where(static line => line.StartsWith("BranchIfLessThanSigned", StringComparison.Ordinal)));
    }

    [Fact]
    public void ABodyIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => Normalizer().Rewrite(null!));

    // The loop an inlined iterator over an array leaves: the test has no sign, the counter takes the next value first thing in the
    // loop, and the loop reads the next value.
    private static (CilOperation, CilOperand)[] StoredFirst() =>
    [
        Constant(-1), Store(Counter), // 0, 1
        Constant(0), Store(Sum), // 2, 3
        Jump(CilOperation.Branch, 11), // 4: the entry
        Load(NextValue), Store(Counter), // 5, 6: the head
        Load(Sum), Load(NextValue), Simple(CilOperation.Add), Store(Sum), // 7-10
        Load(Counter), Constant(1), Simple(CilOperation.Add), Store(NextValue), // 11-14: the test
        Load(NextValue), Load(BoundLocal), Jump(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 19), // 15-17
        Jump(CilOperation.Branch, 5), // 18
        Load(Sum), Simple(CilOperation.Return), // 19, 20: the exit
    ];

    [Fact]
    public void ALoopThatStoresItsCounterFirstThingCountsAsACountedLoop() =>
        Assert.Equal(
        [
            "LoadInt32 0", "StoreLocal 0", "LoadInt32 0", "StoreLocal 3", "Branch -> 13",
            "LoadLocal 3", "LoadLocal 0", "Add", "StoreLocal 3",
            "LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0",
            "LoadLocal 0", "LoadLocal 2", "BranchIfLessThanUnsigned -> 5",
            "LoadLocal 3", "Return",
        ], Text(Normalizer().Rewrite(Body(StoredFirst()))));

    // Where the counter starts, even after the loop in the code, only has to be outside it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoopWhoseCounterStartsAnywhereReadsItForTheNextValue(bool after)
    {
        var code = StoredFirst();
        code[0] = (CilOperation.LoadArgument, new CilOperand.Index(0));
        if (after)
        {
            code[0] = Jump(CilOperation.Branch, 21);
            code[1] = Simple(CilOperation.Nop);
            code = [.. code, Constant(-1), Store(Counter), Jump(CilOperation.Branch, 2)];
        }

        var text = Text(Normalizer().Rewrite(Body(code)));

        Assert.Equal(["LoadLocal 0", "LoadInt32 1", "Add", "StoreLocal 0"], text[4..8]);
        Assert.Equal(["LoadLocal 3", "LoadLocal 0", "Add", "StoreLocal 3"], text[9..13]);
    }

    // The step back comes before the jump of a way out that lies elsewhere.
    [Fact]
    public void ACounterReadAfterALoopThatStoresItFirstStepsBackOnTheWayOut()
    {
        var code = StoredFirst();
        code[17] = Jump(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 20);
        code = [.. code[..19], Simple(CilOperation.Nop), Load(Counter), Simple(CilOperation.Return)];

        Assert.Equal(
            ["BranchIfLessThanUnsigned -> 5", "LoadLocal 0", "LoadInt32 1", "Subtract", "StoreLocal 0", "Branch -> 22", "Nop", "LoadLocal 0", "Return"],
            Text(Normalizer().Rewrite(Body(code)))[15..]);
    }

    // The body reads the next value past a store on the way back as well.
    [Fact]
    public void ALoopThatReadsTheNextValueReadsTheCounter()
    {
        var code = Base();
        code[6] = Load(NextValue);

        Assert.Equal(Text(Normalizer().Rewrite(Body(Base()))), Text(Normalizer().Rewrite(Body(code))));
    }

    public static TheoryData<string> UnprovenCopies() =>
    [
        "the next value read before the loop", "the next value read after the loop", "the counter stored in the loop", "the counter stored only in the loop",
        "a loop entered past the head", "another way back to the head", "a branch to the store",
    ];

    [Theory]
    [MemberData(nameof(UnprovenCopies))]
    public void ALoopWhoseNextValueMayDifferFromTheCounterStaysAsItIs(string shape)
    {
        var code = StoredFirst();
        switch (shape)
        {
            case "the next value read before the loop": code[2] = Load(NextValue); break;
            case "the next value read after the loop": code[19] = Load(NextValue); break;
            case "the counter stored in the loop": code[10] = Store(Counter); break;
            case "the counter stored only in the loop": code[1] = Simple(CilOperation.Pop); code[10] = Store(Counter); break;
            case "a loop entered past the head":
                code = [(CilOperation.LoadArgument, new CilOperand.Index(0)), Jump(CilOperation.BranchIfTrue, 7), .. code];
                Retarget(code, from: 0, by: 2);
                break;
            case "another way back to the head":
                code = [.. code[..9], Simple(CilOperation.Pop), Jump(CilOperation.BranchIfTrue, 5), .. code[11..]];
                break;
            case "a branch to the store":
                code = [.. code[..7], Load(Sum), Jump(CilOperation.BranchIfTrue, 6), Load(NextValue), Store(Sum), .. code[11..]];
                break;
        }
        var body = Body(code);

        Assert.Same(body, Normalizer().Rewrite(body));
    }

    // With the counter's store on the way back, entering at the head finds another next value than the counter.
    [Fact]
    public void ALoopEnteredAtItsHeadKeepsTheNextValue()
    {
        var code = Base();
        code[6] = Load(NextValue);
        code = [(CilOperation.LoadArgument, new CilOperand.Index(0)), Jump(CilOperation.BranchIfTrue, 5), .. code];
        Retarget(code, from: 0, by: 2);
        var body = Body(code);

        Assert.Same(body, Normalizer().Rewrite(body));
    }

    private static NextIndexLoopNormalizer Normalizer() =>
        new(new NonFallthroughEntryFinder(), new BranchLandingReader(), new RangeEntryChecker());

    // Every branch from index on moves by that many instructions.
    private static void Retarget((CilOperation Operation, CilOperand Operand)[] code, int from, int by = 1)
    {
        for (var index = 0; index < code.Length; index++)
        {
            if (code[index].Operand is CilOperand.BranchTarget { Offset: var target } && target >= from)
            {
                code[index] = (code[index].Operation, new CilOperand.BranchTarget(target + by));
            }
        }
    }

    private static CilMethodBody Body((CilOperation Operation, CilOperand Operand)[] code, CliValueKind kind = CliValueKind.I4) =>
        new(Owner, 2, [kind, kind, kind, CliValueKind.I4],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);

    private static string[] Text(CilMethodBody body) =>
        [.. body.Instructions.Select(static instruction => instruction.Operand switch
        {
            CilOperand.Index { Value: var index } => $"{instruction.Operation} {index}",
            CilOperand.ConstantI4 { Value: var value } => $"{instruction.Operation} {value}",
            CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation} -> {target}",
            _ => $"{instruction.Operation}",
        })];

    private static (CilOperation, CilOperand) Load(int local) => (CilOperation.LoadLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) Store(int local) => (CilOperation.StoreLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) Constant(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static (CilOperation, CilOperand) Simple(CilOperation operation) => (operation, new CilOperand.None());

    private static (CilOperation, CilOperand) Jump(CilOperation operation, int target) => (operation, new CilOperand.BranchTarget(target));
}
