// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The range test against the loops it guards, run, not read: each loop shape a condition reader recognizes is built in
// memory, its condition read, and the test written over runs at a range of offsets. Then, for counters and bounds at
// and around zero, the array lengths a run may need and the ends of int, an interpreter runs the loop as written,
// entered at its condition, and records the counter wherever the reader says the body reads it, while an evaluator
// runs the test with the same values on entry. Wherever the test passes, every index the body reads (each read counter
// plus every offset of the run) lies within the array: the copy's accesses, which check nothing, are then exactly the
// checked accesses that would not throw. And for the loops counting by one, a loop that runs and reads only within the
// array passes the test, so the copy is not left for the fallback where it would have served.
public sealed class ElementRangeSoundnessTests
{
    private const int Counter = 0;
    private const int BoundArgument = 1;
    private const int ArrayArgument = 2;
    // More iterations than any loop that keeps within the longest array can run.
    private const int IterationCap = 200;

    private static readonly AssemblyIdentity Assembly = new("ElementRangeSoundness");
    private static readonly MethodDefinitionModel Owner =
        new(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 0);

    private static readonly int[] Values =
    [
        int.MinValue, int.MinValue + 1, int.MinValue + 7, -9, -2, -1, 0, 1, 2, 3, 7, 8, 9, 16, 17,
        int.MaxValue - 8, int.MaxValue - 1, int.MaxValue,
    ];

    private static readonly int[] Lengths = [0, 1, 2, 3, 7, 8, 9, 16, 17, 24];

    private static readonly (int Min, int Max)[] Offsets = [(0, 0), (-1, 0), (0, 1), (-2, 3), (1, 2), (-3, -1)];

    public static TheoryData<string> Shapes() => [.. Loops().Select(static shape => shape.Name)];

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ATestThatPassesLeavesEveryReadIndexWithinItsArray(string name)
    {
        var shape = Loops().Single(shape => shape.Name == name);
        var condition = Assert.IsType<ByRefLoopCondition>(shape.Reader.Read(shape.Loop));
        var checkedCases = 0;
        var passed = 0;
        foreach (var (min, max) in Offsets)
        {
            var run = new ElementRun(new CilInstruction(0, 1, CilOperation.LoadArgument, new CilOperand.Index(ArrayArgument)), min, max);
            foreach (var start in Values)
            {
                // A loop riding along with one holding it starts at a constant, which the test then reads in place of
                // the counter.
                foreach (var initial in new int?[] { null, start })
                {
                    var test = new ElementRangeTestWriter().Write(condition, initial, [run]).Failure;
                    foreach (var bound in shape.ConstantBound is { } constant ? new[] { constant } : Values)
                    {
                        var reads = Run(shape.Loop, condition, start, bound);
                        foreach (var length in Lengths)
                        {
                            var within = reads.Finished && reads.Counters.All(counter =>
                                (long)counter + min >= 0 && (long)counter + max < length);
                            // A loop that ran on past the cap read outside even the longest array.
                            Assert.True(reads.Finished || !reads.Counters.All(counter =>
                                (long)counter + min >= 0 && (long)counter + max < length));
                            var fails = Evaluate(test, start, bound, length);
                            checkedCases++;
                            if (fails) continue;
                            passed++;
                            Assert.True(within,
                                $"{name}: offsets {min}..{max}, counter {start}, bound {bound}, length {length} passed the test " +
                                "but the loop reads outside the array");
                        }
                    }
                }
            }
        }
        // The theory is not empty: tests pass where the loop keeps within its array.
        Assert.True(passed > 0 && passed < checkedCases, $"{name}: {passed} of {checkedCases} passed");
    }

    [Theory]
    [MemberData(nameof(Shapes))]
    public void ALoopCountingByOneThatReadsWithinItsArrayPassesTheTest(string name)
    {
        var shape = Loops().Single(shape => shape.Name == name);
        if (!shape.Exact) return;
        var condition = Assert.IsType<ByRefLoopCondition>(shape.Reader.Read(shape.Loop));
        var ran = 0;
        foreach (var (min, max) in Offsets)
        {
            var test = new ElementRangeTestWriter().Write(condition, null,
                [new ElementRun(new CilInstruction(0, 1, CilOperation.LoadArgument, new CilOperand.Index(ArrayArgument)), min, max)]).Failure;
            foreach (var start in Values)
            {
                foreach (var bound in shape.ConstantBound is { } constant ? new[] { constant } : Values)
                {
                    var reads = Run(shape.Loop, condition, start, bound);
                    if (!reads.Finished || reads.Counters.Count == 0) continue;
                    foreach (var length in Lengths)
                    {
                        if (!reads.Counters.All(counter => (long)counter + min >= 0 && (long)counter + max < length)) continue;
                        ran++;
                        Assert.False(Evaluate(test, start, bound, length),
                            $"{name}: offsets {min}..{max}, counter {start}, bound {bound}, length {length} reads within the " +
                            "array but fails the test");
                    }
                }
            }
        }
        Assert.True(ran > 0, name);
    }

    // The loop shapes, each with its reader: Exact where it counts by one, so its range is every value it reads.
    private static IEnumerable<Shape> Loops()
    {
        foreach (var step in new[] { 1, 2, 3 })
        {
            yield return new($"i < n, step {step}", new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()),
                Loop([Read(), .. Rising(step)], [Load(Counter), Argument(BoundArgument), Back(CilOperation.BranchIfLessThanSigned)]), null,
                step == 1);
        }
        foreach (var step in new[] { 1, 2 })
        {
            yield return new($"i <= n, step {step}", new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()),
                Loop([Read(), .. Rising(step)], [Load(Counter), Argument(BoundArgument), Back(CilOperation.BranchIfLessThanOrEqualSigned)]),
                null, step == 1);
            yield return new($"i >= n falling, step {step}", new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()),
                Loop([Read(), .. Falling(step)], [Load(Counter), Argument(BoundArgument), Back(CilOperation.BranchIfGreaterThanOrEqualSigned)]),
                null, step == 1);
            yield return new($"i > n falling, step {step}", new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()),
                Loop([Read(), .. Falling(step)], [Load(Counter), Argument(BoundArgument), Back(CilOperation.BranchIfGreaterThanSigned)]),
                null, step == 1);
        }
        foreach (var (step, constant, inclusive) in new[] { (8, 8, true), (8, 7, false), (4, 4, true), (1, 1, true), (1, 0, false) })
        {
            var branch = inclusive ? CilOperation.BranchIfGreaterThanOrEqualSigned : CilOperation.BranchIfGreaterThanSigned;
            yield return new($"n - i >= {constant}{(inclusive ? "" : " exclusive")}, step {step}", new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()),
                Loop([Read(), .. Rising(step)],
                    [Argument(BoundArgument), Load(Counter), Simple(CilOperation.Subtract), Constant(constant), Back(branch)]),
                null, false);
            yield return new($"i >= {constant}{(inclusive ? "" : " exclusive")} falling first, step {step}", new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst()),
                Loop([.. Falling(step), Read()], [Load(Counter), Constant(constant), Back(branch)]), constant, false);
        }
    }

    // The counter values the body reads, entered at the condition with the counter and the bound given; Finished is
    // false where the loop ran past the cap.
    private static (List<int> Counters, bool Finished) Run(ByRefLoop loop, ByRefLoopCondition condition, int start, int bound)
    {
        var instructions = loop.Body.Instructions;
        var counter = start;
        var counters = new List<int>();
        var stack = new Stack<long>();
        var pc = loop.Condition;
        var iterations = 0;
        while (pc < instructions.Length)
        {
            if (pc >= condition.ReadsFrom && pc < condition.ReadsTo) counters.Add(counter);
            var instruction = instructions[pc];
            pc++;
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                    break;
                case CilOperation.LoadLocal:
                    stack.Push(counter);
                    break;
                case CilOperation.LoadArgument:
                    stack.Push(bound);
                    break;
                case CilOperation.LoadInt32:
                    stack.Push(((CilOperand.ConstantI4)instruction.Operand).Value);
                    break;
                case CilOperation.StoreLocal:
                    counter = (int)stack.Pop();
                    break;
                case CilOperation.Add or CilOperation.Subtract:
                    var right = (int)stack.Pop();
                    var left = (int)stack.Pop();
                    stack.Push(unchecked(instruction.Operation == CilOperation.Add ? left + right : left - right));
                    break;
                default:
                    var second = (int)stack.Pop();
                    var first = (int)stack.Pop();
                    var taken = instruction.Operation switch
                    {
                        CilOperation.BranchIfLessThanSigned => first < second,
                        CilOperation.BranchIfLessThanOrEqualSigned => first <= second,
                        CilOperation.BranchIfGreaterThanSigned => first > second,
                        CilOperation.BranchIfGreaterThanOrEqualSigned => first >= second,
                        _ => throw new InvalidOperationException($"The loop holds no {instruction.Operation}."),
                    };
                    if (!taken) return (counters, true);
                    if (++iterations > IterationCap) return (counters, false);
                    pc = ((CilOperand.BranchTarget)instruction.Operand).Offset;
                    break;
            }
        }
        return (counters, true);
    }

    // Whether the test pushes 1 with the counter and the bound on entry and an array of the length given: ints and longs
    // as the CLI computes them.
    private static bool Evaluate(ImmutableArray<CilInstruction> test, int start, int bound, int length)
    {
        var stack = new Stack<(long Value, bool Long)>();
        foreach (var instruction in test)
        {
            switch (instruction.Operation)
            {
                case CilOperation.Nop:
                    break;
                case CilOperation.LoadInt32:
                    stack.Push((((CilOperand.ConstantI4)instruction.Operand).Value, false));
                    break;
                case CilOperation.LoadInt64:
                    stack.Push((((CilOperand.ConstantI8)instruction.Operand).Value, true));
                    break;
                case CilOperation.LoadLocal:
                    Assert.Equal(Counter, ((CilOperand.Index)instruction.Operand).Value);
                    stack.Push((start, false));
                    break;
                case CilOperation.LoadArgument:
                    var argument = ((CilOperand.Index)instruction.Operand).Value;
                    Assert.True(argument is BoundArgument or ArrayArgument);
                    // The array's slot holds a reference, which only ldlen reads.
                    stack.Push(argument == BoundArgument ? (bound, false) : (-1, false));
                    break;
                case CilOperation.LoadArrayLength:
                    Assert.Equal(-1, stack.Pop().Value);
                    stack.Push((length, false));
                    break;
                case CilOperation.ConvertInt64:
                    stack.Push((stack.Pop().Value, true));
                    break;
                case CilOperation.ConvertInt32:
                    stack.Push(((int)stack.Pop().Value, false));
                    break;
                case CilOperation.Add or CilOperation.Subtract or CilOperation.BitwiseOr:
                    var right = stack.Pop();
                    var left = stack.Pop();
                    Assert.Equal(left.Long, right.Long);
                    var value = instruction.Operation switch
                    {
                        CilOperation.Add => unchecked(left.Value + right.Value),
                        CilOperation.Subtract => unchecked(left.Value - right.Value),
                        _ => left.Value | right.Value,
                    };
                    stack.Push((left.Long ? value : unchecked((int)value), left.Long));
                    break;
                case CilOperation.CompareLessThanSigned or CilOperation.CompareGreaterThanSigned:
                    var high = stack.Pop();
                    var low = stack.Pop();
                    Assert.Equal(low.Long, high.Long);
                    var less = instruction.Operation == CilOperation.CompareLessThanSigned;
                    stack.Push((less ? (low.Value < high.Value ? 1 : 0) : (low.Value > high.Value ? 1 : 0), false));
                    break;
                default:
                    throw new InvalidOperationException($"The test holds no {instruction.Operation}.");
            }
        }
        var result = Assert.Single(stack);
        Assert.False(result.Long);
        return result.Value != 0;
    }

    private sealed record Shape(string Name, IByRefLoopConditionReader Reader, ByRefLoop Loop, int? ConstantBound, bool Exact);

    private static (CilOperation, CilOperand)[] Rising(int step) =>
        [Load(Counter), Constant(step), Simple(CilOperation.Add), Store(Counter)];

    private static (CilOperation, CilOperand)[] Falling(int step) =>
        [Load(Counter), Constant(step), Simple(CilOperation.Subtract), Store(Counter)];

    // Where the body reads the counter: the reader's ReadsFrom to ReadsTo must hold it.
    private static (CilOperation, CilOperand) Read() => Simple(CilOperation.Nop);

    // The head at 0, the body, then the condition, whose last instruction branches back to the head.
    private static ByRefLoop Loop((CilOperation Operation, CilOperand Operand)[] body, (CilOperation Operation, CilOperand Operand)[] condition)
    {
        (CilOperation Operation, CilOperand Operand)[] code = [Simple(CilOperation.Nop), .. body, .. condition];
        var method = new CilMethodBody(Owner, 4, [CliValueKind.I4],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Operation, instruction.Operand))]);
        return new ByRefLoop(method, 0, 1 + body.Length, code.Length - 1, new HashSet<int> { 0 });
    }

    private static (CilOperation, CilOperand) Load(int local) => (CilOperation.LoadLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) Store(int local) => (CilOperation.StoreLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) Argument(int argument) => (CilOperation.LoadArgument, new CilOperand.Index(argument));

    private static (CilOperation, CilOperand) Constant(int value) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static (CilOperation, CilOperand) Simple(CilOperation operation) => (operation, new CilOperand.None());

    private static (CilOperation, CilOperand) Back(CilOperation operation) => (operation, new CilOperand.BranchTarget(0));
}
