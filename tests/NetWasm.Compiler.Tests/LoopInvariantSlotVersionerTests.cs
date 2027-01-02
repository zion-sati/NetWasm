// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The versioner over in-memory bodies with the loops it is given: the tests ahead of a loop, the copy they guard, the
// way out of it, and what a failed test runs.
public sealed class LoopInvariantSlotVersionerTests
{
    private static readonly AssemblyIdentity Assembly = new("LoopInvariantSlotVersionerUnitTests");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CilOperand Element = new CilOperand.TypeIdentity(Int32);
    private static readonly CilOperand None = new CilOperand.None();

    // for (i = 0; i < n; i++) sum += a[i]; with a in argument 0 and n in argument 1.
    private const int Jump = 2, Head = 3, Condition = 13, Back = 15;

    private static readonly (CilOperation, CilOperand)[] Sum =
    [
        Int(0), (CilOperation.StoreLocal, Index(0)), (CilOperation.Branch, Target(Condition)),
        Arg(0), Local(0), (CilOperation.LoadArrayElement, Element), Local(1), (CilOperation.Add, None), (CilOperation.StoreLocal, Index(1)),
        Local(0), Int(1), (CilOperation.Add, None), (CilOperation.StoreLocal, Index(0)),
        Local(0), Arg(1), (CilOperation.BranchIfLessThanSigned, Target(Head)),
        Local(1), (CilOperation.Return, None),
    ];

    private static readonly InvariantSlotLoop SumLoop = new(Head, Condition, Back, [], [new InvariantSlot(true, 0, null, false)], false);

    [Fact]
    public void RejectsMissingCollaboratorsAndBodies()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new Stacks();
        var planner = new Planner();
        var fallback = InFunctionLoopVersionFallback.Instance;
        var methods = new Marks();
        var proofs = new MovedProofCarrier();
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantSlotVersioner(null!, stacks, planner, fallback, methods, proofs, true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantSlotVersioner(graphs, null!, planner, fallback, methods, proofs, true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantSlotVersioner(graphs, stacks, null!, fallback, methods, proofs, true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantSlotVersioner(graphs, stacks, planner, null!, methods, proofs, true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantSlotVersioner(graphs, stacks, planner, fallback, null!, proofs, true));
        Assert.Throws<ArgumentNullException>(() => new LoopInvariantSlotVersioner(graphs, stacks, planner, fallback, methods, null!, true));
        Assert.Throws<ArgumentNullException>(() => Versioner(planner).Rewrite(null!));
    }

    // What is proven of an instruction holds in the loop and in its copy, and of one outside the loop where it is.
    [Fact]
    public void AProofReachesTheCopyToo()
    {
        var body = Body(Sum);
        body = body with { ArrayBoundsProof = new(body.Instructions, body.Locals, body.LocalSignatureTypes, [0, Head + 1, Back + 1]) };

        var result = Versioner(new Planner(SumLoop with { Slots = [new InvariantSlot(true, 0, null, false)] })).Rewrite(body);

        var proof = result.ArrayBoundsProof!;
        Assert.True(proof.Describes(result.Instructions, result.Locals, result.LocalSignatureTypes));
        // The test's two instructions and the jump into the copy lie ahead of it, a branch out of it and the jump behind it.
        var copy = Jump + 3;
        var grown = copy + Back - Head + 2 - Jump;
        Assert.Equal([0, copy + 1, Head + 1 + grown, Back + 1 + grown], proof.AccessOffsets.Order());
        Assert.Equal(body.Instructions[Head + 1].Operation, result.Instructions[copy + 1].Operation);
        Assert.Equal(body.Instructions[Back + 1].Operation, result.Instructions[Back + 1 + grown].Operation);
    }

    // The jump into the loop becomes: a test of each slot, a jump into the copy's condition, the copy, a jump past the
    // loop, and, where a test fails, the jump into the loop as written.
    [Fact]
    public void GuardsACopyWithATestOfEachSlot()
    {
        var body = Body(Sum);
        var loop = SumLoop with { Slots = [new InvariantSlot(false, 2, null, false), new InvariantSlot(true, 0, null, false)] };

        var result = Versioner(new Planner(loop)).Rewrite(body);

        var copy = Body(Sum).Instructions[Head..(Back + 1)];
        var tests = new[] { CilOperation.LoadLocal, CilOperation.BranchIfFalse, CilOperation.LoadArgument, CilOperation.BranchIfFalse };
        Assert.Equal(
            [
                CilOperation.LoadInt32, CilOperation.StoreLocal, .. tests, CilOperation.Branch,
                .. copy.Select(static instruction => instruction.Operation), CilOperation.Branch, CilOperation.Branch,
                .. body.Instructions[Head..].Select(static instruction => instruction.Operation),
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal([new CilOperand.Index(2), new CilOperand.Index(0)], [result.Instructions[2].Operand, result.Instructions[4].Operand]);
        var copyStart = Jump + tests.Length + 1;
        var failure = copyStart + copy.Length + 1;
        var original = failure + 1;
        // Both tests fail to the jump into the loop as written, which goes to its condition.
        Assert.Equal(new CilOperand.BranchTarget(failure), result.Instructions[3].Operand);
        Assert.Equal(new CilOperand.BranchTarget(failure), result.Instructions[5].Operand);
        Assert.Equal(new CilOperand.BranchTarget(original + Condition - Head), result.Instructions[failure].Operand);
        // The copy is entered at its condition, branches back to its own head, and leaves past the loop.
        Assert.Equal(new CilOperand.BranchTarget(copyStart + Condition - Head), result.Instructions[copyStart - 1].Operand);
        Assert.Equal(new CilOperand.BranchTarget(copyStart), result.Instructions[copyStart + Back - Head].Operand);
        Assert.Equal(new CilOperand.BranchTarget(original + Back - Head + 1), result.Instructions[failure - 1].Operand);
        // The loop as written still branches to itself.
        Assert.Equal(new CilOperand.BranchTarget(original), result.Instructions[original + Back - Head].Operand);
        // Each copied instruction reports its own line; the rest report the jump's.
        for (var index = 0; index < copy.Length; index++)
        {
            Assert.Equal(copy[index].LineOffset, result.Instructions[copyStart + index].SequencePointOffset);
        }
        Assert.All(result.Instructions[Jump..copyStart], static instruction => Assert.Equal(Jump, instruction.LineOffset));
        Assert.Equal(Math.Max(body.MaxStack, 2), result.MaxStack);
    }

    // A call copied into the copy is the same call of the program as read: the copy keeps each instruction's site.
    [Fact]
    public void TheCopyKeepsEachInstructionsCallSite()
    {
        var body = CallSiteStamps.Stamp(Body(Sum));

        var result = Versioner(new Planner(SumLoop)).Rewrite(body);

        for (var index = 0; index < body.Instructions.Length; index++)
            Assert.Equal(index is >= Head and <= Back ? 2 : 1, CallSiteStamps.Copies(body, result, index));
        // What the versioner adds (the tests, the jumps into and out of the copy) names no call.
        Assert.Equal(result.Instructions.Length - body.Instructions.Length - (Back - Head + 1),
            result.Instructions.Count(static instruction => instruction.CallSite == 0));
    }

    // A lowered runtime-async method's suspension return in the loop is one in the copy too (CilInstruction.Suspends):
    // without the mark, a suspension inside a try read as a return leaving the try (NW1002). The loop's body returns
    // its sum where the sum is not zero.
    [Fact]
    public void TheCopyKeepsASuspensionReturn()
    {
        (CilOperation, CilOperand)[] returning =
        [
            .. Sum[..Head],
            Local(1), (CilOperation.BranchIfTrue, Target(Head + 3)), Local(1), (CilOperation.Return, None),
            (CilOperation.Nop, None), (CilOperation.Nop, None),
            .. Sum[(Head + 6)..],
        ];
        var body = Body(returning);
        body = body with
        {
            Instructions = body.Instructions.SetItem(Head + 3, body.Instructions[Head + 3] with { Suspends = true }),
        };

        var result = Versioner(new Planner(SumLoop)).Rewrite(body);

        Assert.NotSame(body, result);
        var suspensions = result.Instructions.Where(static instruction => instruction.Suspends).ToArray();
        Assert.Equal(2, suspensions.Length);
        Assert.All(suspensions, static instruction => Assert.Equal(CilOperation.Return, instruction.Operation));
        Assert.False(result.Instructions[^1].Suspends);
    }

    // A copied load of an address slot is marked with the address's element type; loads of other slots are not.
    [Fact]
    public void MarksTheCopysLoadsOfAnAddressSlot()
    {
        // for (...) { sum += a[i]; *r = 1; i++; } with r in local 2
        const int at = 9;
        (CilOperation, CilOperand)[] code =
        [
            .. Sum[..at].Select(ShiftFrom(at, 3)),
            Local(2), Int(1), (CilOperation.StoreObject, Element),
            .. Sum[at..].Select(ShiftFrom(at, 3)),
        ];
        var loop = new InvariantSlotLoop(Head, Condition + 3, Back + 3, [], [new InvariantSlot(false, 2, Int32, false)], false);
        var marks = new Marks();

        var result = Versioner(new Planner(loop), methods: marks).Rewrite(Body(code));

        var calls = result.Instructions.Select((instruction, index) => (instruction, index))
            .Where(static entry => entry.instruction.Operation == CilOperation.Call).ToList();
        var call = Assert.Single(calls);
        Assert.Equal(new CilOperand.MethodInstance(marks.Mark), call.instruction.Operand);
        Assert.Equal((CilOperation.LoadLocal, (CilOperand)new CilOperand.Index(2)),
            (result.Instructions[call.index - 1].Operation, result.Instructions[call.index - 1].Operand));
        Assert.Equal([Int32], marks.Elements);
        // The copy, one longer for the mark, still branches back to its head.
        var copyStart = Jump + 3;
        Assert.Equal(new CilOperand.BranchTarget(copyStart), result.Instructions[copyStart + Back + 3 - Head + 1].Operand);
    }

    // Where the fallback names a twin, a failed test runs it in place of the loop as written, and other ways into the
    // loop's condition go to the tests.
    [Fact]
    public void AFailedTestRunsTheTwin()
    {
        // if (n == 0) goto condition; then the loop.
        (CilOperation, CilOperand)[] code =
        [
            Arg(1), (CilOperation.BranchIfFalse, Target(Condition + 2)),
            .. Sum.Select(Shift(2)),
        ];
        var loop = SumLoop with { Head = Head + 2, Condition = Condition + 2, Back = Back + 2, Entries = [1] };
        var fallback = new Twin();

        var result = Versioner(new Planner(loop), fallback).Rewrite(Body(code));

        Assert.Equal(Jump + 2, fallback.Jump);
        Assert.Equal([1], fallback.Entries);
        Assert.Equal(new CilOperand.BranchTarget(Jump + 2), result.Instructions[1].Operand);
        var test = result.Instructions[Jump + 3];
        Assert.Equal(CilOperation.BranchIfFalse, test.Operation);
        var failure = ((CilOperand.BranchTarget)test.Operand).Offset;
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Return], result.Instructions[failure..(failure + 2)].Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.ConstantI4(7), result.Instructions[failure].Operand);
    }

    // An object slot stored past the loop runs the loop as written when a test fails: no twin is asked for.
    [Fact]
    public void ASlotStoredPastTheLoopKeepsTheLoopAsWritten()
    {
        var fallback = new Twin();
        var loop = SumLoop with { Slots = [new InvariantSlot(true, 0, null, StoredPast: true)] };

        var result = Versioner(new Planner(loop), fallback).Rewrite(Body(Sum));

        Assert.Equal(-1, fallback.Jump);
        Assert.DoesNotContain(result.Instructions, static instruction => instruction.Operand is CilOperand.ConstantI4 { Value: 7 });
    }

    // A loop holding loops is copied only where a twin takes its original; the loops it holds are then not copied
    // again. Without a twin it is left, and the loops it holds are copied in their turn.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANestIsCopiedWholeOnlyWithATwin(bool twin)
    {
        var outer = SumLoop with { Nested = true };
        var inner = SumLoop with { Head = Head + 1, Condition = Condition - 1, Back = Back - 1 };
        var fallback = new Twin { Answers = twin };

        var result = Versioner(new Planner(inner, outer), fallback).Rewrite(Body(Sum));

        // One copy either way, and the twin only where there is one.
        Assert.Single(result.Instructions, static instruction => instruction.Operation == CilOperation.BranchIfFalse);
        Assert.Equal(twin, result.Instructions.Any(static instruction => instruction.Operand is CilOperand.ConstantI4 { Value: 7 }));
        Assert.Equal(twin ? Jump : Head, fallback.Jump);
    }

    // Disabled, a body with protected regions or a loop twin's, or no loop planned: the body as it was.
    [Theory]
    [InlineData("disabled")]
    [InlineData("regions")]
    [InlineData("twin")]
    [InlineData("no loops")]
    [InlineData("stack at the jump")]
    [InlineData("jump unreached")]
    public void LeavesTheBodyAsItWas(string why)
    {
        var body = Body(Sum);
        if (why == "regions")
        {
            body = body with { ExceptionRegions = [new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 2, 2, 1, null, null)] };
        }
        if (why == "twin") body = body with { Method = body.Method with { LoopTwinOf = body.Method.Key } };
        var stacks = new Stacks { AtJump = why == "stack at the jump" ? [CliValueKind.I4] : [], Unreached = why == "jump unreached" };

        var result = Versioner(new Planner(why == "no loops" ? [] : [SumLoop]), stacks: stacks, enabled: why != "disabled").Rewrite(body);

        Assert.Same(body, result);
    }

    // A loop whose branch back is unconditional leaves the copy by its condition's own branch out, so nothing follows
    // the copy but what a failed test runs.
    [Fact]
    public void ACopyEndingInItsBranchBackNeedsNoWayOut()
    {
        // head: sum += a[i]; i++; condition: if (i >= n) goto out; goto head; out: return sum
        (CilOperation, CilOperand)[] code =
        [
            .. Sum[..Condition],
            Local(0), Arg(1), (CilOperation.BranchIfGreaterThanOrEqualSigned, Target(Back + 2)), (CilOperation.Branch, Target(Head)),
            Local(1), (CilOperation.Return, None),
        ];
        var loop = SumLoop with { Back = Back + 1 };

        var result = Versioner(new Planner(loop)).Rewrite(Body(code));

        var copyStart = Jump + 3;
        var copyEnd = copyStart + Back + 1 - Head;
        Assert.Equal(new CilOperand.BranchTarget(copyStart), result.Instructions[copyEnd].Operand);
        // Next: the failed test's jump into the loop as written.
        Assert.Equal(CilOperation.Branch, result.Instructions[copyEnd + 1].Operation);
        Assert.Equal(new CilOperand.BranchTarget(copyEnd + 2 + Condition - Head), result.Instructions[copyEnd + 1].Operand);
        // The copy's way out goes where the loop's does.
        Assert.Equal(new CilOperand.BranchTarget(copyEnd + 2 + Back + 2 - Head), result.Instructions[copyEnd - 1].Operand);
    }

    // A loop with element ranges tests them after its slots, in one branch to the same failure, and its copy carries
    // each covered index's mark after the instruction that ends the index; the stack leaves room for the range test and
    // for the array a mark pushes over its index.
    [Fact]
    public void TestsALoopsElementRangesAndMarksItsIndexes()
    {
        var ranges = new LoopElementRanges([new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(9))], 3, [(true, 0)],
            ImmutableDictionary<int, ImmutableArray<CilInstruction>>.Empty.Add(Head + 1,
                [new(0, 1, CilOperation.Nop, None), new(0, 1, CilOperation.Duplicate, None)]));

        var result = Versioner(new Planner(SumLoop with { Ranges = ranges })).Rewrite(Body(Sum));

        var code = result.Instructions;
        Assert.Equal([CilOperation.LoadArgument, CilOperation.BranchIfFalse, CilOperation.LoadInt32, CilOperation.BranchIfTrue, CilOperation.Branch],
            code[Jump..(Jump + 5)].Select(static instruction => instruction.Operation));
        Assert.Equal(code[Jump + 1].Operand, code[Jump + 3].Operand);
        Assert.Equal(new CilOperand.ConstantI4(9), code[Jump + 2].Operand);
        // The copy's head is at Jump + 5; its index load (Head + 1) is followed by the mark.
        var index = Jump + 5 + 1;
        Assert.Equal((CilOperation.LoadLocal, CilOperation.Nop, CilOperation.Duplicate, CilOperation.LoadArrayElement),
            (code[index].Operation, code[index + 1].Operation, code[index + 2].Operation, code[index + 3].Operation));
        // The copy, two longer for the mark, still branches back to its head.
        Assert.Equal(new CilOperand.BranchTarget(code[Jump + 5].Offset), code[Jump + 5 + Back - Head + 2].Operand);
        Assert.Equal(3, result.MaxStack);
        Assert.Equal(4, Versioner(new Planner(SumLoop with { Ranges = ranges with { Stack = 1 } })).Rewrite(Body(Sum) with { MaxStack = 3 }).MaxStack);
    }

    // The stack the tests need: one slot at a time, or every argument for a twin's call.
    [Theory]
    [InlineData(0, 2)]
    [InlineData(5, 5)]
    public void LeavesRoomOnTheStack(int maxStack, int expected)
    {
        var body = Body(Sum) with { MaxStack = maxStack };

        Assert.Equal(expected, Versioner(new Planner(SumLoop)).Rewrite(body).MaxStack);
    }

    private static Func<(CilOperation Operation, CilOperand Operand), (CilOperation, CilOperand)> Shift(int by) => ShiftFrom(0, by);

    // Branches to from or past it move by `by`, as an insertion at from moves them.
    private static Func<(CilOperation Operation, CilOperand Operand), (CilOperation, CilOperand)> ShiftFrom(int from, int by) =>
        instruction => instruction.Operand is CilOperand.BranchTarget { Offset: var target } && target >= from
            ? (instruction.Operation, Target(target + by))
            : instruction;

    private static (CilOperation, CilOperand) Arg(int index) => (CilOperation.LoadArgument, Index(index));

    private static (CilOperation, CilOperand) Local(int index) => (CilOperation.LoadLocal, Index(index));

    private static (CilOperation, CilOperand) Int(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilOperand.Index Index(int index) => new(index);

    private static CilOperand.BranchTarget Target(int offset) => new(offset);

    // A static method of an int array and an int, with an int counter, an int sum and a third local.
    private static CilMethodBody Body((CilOperation Operation, CilOperand Operand)[] code)
    {
        var signature = new MethodSignatureModel(Int32, [CliTypeIdentity.SzArray(Int32), Int32]);
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001), new EntityKey(Assembly, 0x02000001), "Run",
            true, signature, 1);
        return new CilMethodBody(definition, 2, [CliValueKind.I4, CliValueKind.I4, CliValueKind.ManagedReference],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);
    }

    private static LoopInvariantSlotVersioner Versioner(
        Planner planner, ILoopVersionFallback? fallback = null, Marks? methods = null, Stacks? stacks = null, bool enabled = true) =>
        new(new ControlFlowGraphBuilderFactory().Create(), stacks ?? new Stacks(), planner, fallback ?? InFunctionLoopVersionFallback.Instance,
            methods ?? new Marks(), new MovedProofCarrier(), enabled);

    // Gives every instruction an empty entry stack, or AtJump at the jump into the loop, or none there where Unreached.
    private sealed class Stacks : ITypedStackValidator
    {
        public ImmutableArray<CliValueKind> AtJump { get; init; } = [];

        public bool Unreached { get; init; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(graph,
            graph.Blocks.ToImmutableDictionary(static block => block.Index, static _ => ImmutableArray<CliValueKind>.Empty),
            graph.MethodBody.Instructions.Where(instruction => !(Unreached && instruction.Offset == Jump))
                .ToImmutableDictionary(static instruction => instruction.Offset,
                    instruction => instruction.Offset == Jump ? AtJump : ImmutableArray<CliValueKind>.Empty));
    }

    private sealed class Planner(params InvariantSlotLoop[] loops) : ILoopInvariantSlotPlanner
    {
        public ImmutableArray<InvariantSlotLoop> Plan(ValidatedControlFlowGraph controlFlow) => [.. loops];
    }

    // A call of 7 and a return in place of the loop, where Answers.
    private sealed class Twin : ILoopVersionFallback
    {
        public bool Answers { get; init; } = true;

        public int Jump { get; private set; } = -1;

        public IReadOnlyList<int> Entries { get; private set; } = [];

        public ImmutableArray<CilInstruction> Fallback(CilMethodBody body, int jump, IReadOnlyList<int> entries)
        {
            (Jump, Entries) = (jump, [.. entries]);
            return Answers ? [new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(7)), new(0, 1, CilOperation.Return, None)] : [];
        }
    }

    // NonZeroAddress.Of<T>, one model for every T, recording the Ts asked for.
    private sealed class Marks : IVectorLoopMethodResolver
    {
        public MethodInstanceModel Mark { get; } = new(
            new MethodDefinitionModel(new EntityKey(Assembly, 0x06000009), new EntityKey(Assembly, 0x02000009), "Of", true,
                new MethodSignatureModel(CliValueKind.ManagedAddress, [CliValueKind.ManagedAddress]), 1),
            Int32, [], new MethodSignatureModel(CliValueKind.ManagedAddress, [CliValueKind.ManagedAddress]));

        public List<CliTypeIdentity> Elements { get; } = [];

        public MethodInstanceModel Resolve(VectorLoopMethod method, CliTypeIdentity lane)
        {
            Assert.Equal(VectorLoopMethod.NonZeroAddress, method);
            Elements.Add(lane);
            return Mark;
        }
    }
}
