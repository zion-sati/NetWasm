// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Jump threading, as .NET's JIT and LLVM do it: a branch on a value the code reaching it already decides goes where it
// would have gone. Inlining a method that returns from several places, as Int32.CompareTo returns -1 or a select of 1
// and 0, leaves a join whose only code tests the returned value against a constant (`Compare(a, b) < 0`), directly or
// through a comparison an inlined `bool Less(...)` returns: constants and comparisons, a few `br`s on the way (each
// inlined method's return), then a branch.
//   ldc.i4 C; br J      J: [ldc.i4 K]; b<cc> T      the predecessor branches to T, or past the test, itself;
//   select              (falling into J)          the predecessor gets its own copy of the test.
// A test right after a select one of whose values is a constant then tests the select's condition, so the select goes:
//   select(1, 0, t) < 0     never branches;
//   select(1, 0, t) > 0     branches on t;
//   select(-1, b, t) <= 0   branches once on t | (b <= 0).
// Only numbers computed from locals, arguments and constants move or go. A test starts with a value on the stack,
// which no protected region does, and IBranchEntryCounter counts a region's boundaries as entries, so no rewrite crosses one;
// nor does a test whose branch falls into a try, since a predecessor sent past it would branch in.
// No test runs through a loop's header, as LLVM's jump threading does not: a path sent past the header would enter
// the loop a second way, and a loop with two entries is irreducible, which Wasm runs through a dispatcher.
internal sealed class BranchValueThreader(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IControlFlowDominanceAnalyzer dominance,
    IPureInstructionEffectReader effects,
    IBranchEntryCounter entries) : IMethodRewriteRule
{
    // The instructions a select's condition may take to compute; a select's values come from short arms.
    internal const int OperandInstructionLimit = 8;
    // The `br`s a test may follow: one per inlined method returning the value.
    internal const int HopLimit = 4;
    // A threaded join is left tested only after a select, which the next round folds.
    private const int RoundLimit = 3;

    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly IPureInstructionEffectReader _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs are keyed by instruction offset, which threading renumbers.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null)
        {
            return body;
        }
        for (var round = 0; round < RoundLimit; round++)
        {
            var rewritten = RewriteOnce(body);
            if (ReferenceEquals(rewritten, body))
            {
                break;
            }
            body = rewritten;
        }
        return body;
    }

    private CilMethodBody RewriteOnce(CilMethodBody body)
    {
        var instructions = body.Instructions;
        if (!instructions.Any(static instruction => instruction.Operation == CilOperation.Select) &&
            !instructions.Any(static instruction => instruction.Operation == CilOperation.Branch))
        {
            return body;
        }
        var validated = _stacks.Validate(_graphs.Build(body));
        var entryStacks = validated.InstructionEntryStacks;
        var headers = LoopHeaders(validated.Graph);
        var entries = _entries.Count(body);
        var indices = InstructionSpans.Indices(body);
        var tests = new TestBlock?[instructions.Length];
        var jumps = new Dictionary<int, List<int>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            tests[index] = Test(instructions, body.ExceptionRegions, entries, entryStacks, indices, headers, index);
            if (instructions[index].Operation == CilOperation.Branch)
            {
                var target = Target(instructions[index]);
                if (!jumps.TryGetValue(target, out var sources))
                {
                    jumps.Add(target, sources = []);
                }
                sources.Add(index);
            }
        }
        var replacements = new List<CilInstruction>?[instructions.Length];
        var changed = false;
        // Folds first. A fold's instructions are a select's pure operands, the select, and its test up to the first
        // `br`, so no two folds share one; threading below leaves what they took.
        for (var index = 0; index < instructions.Length; index++)
        {
            if (tests[index] is { } test && entries.GetValueOrDefault(instructions[index].Offset) == 0 &&
                Select(body, entries, entryStacks, index - 1) is { } select)
            {
                for (var position = select.Start; position <= test.Last; position++)
                {
                    replacements[position] = [];
                }
                replacements[select.Start] = test.Decides(select, instructions);
                changed = true;
            }
        }
        bool Free(int first, int last)
        {
            for (var index = first; index <= last; index++)
            {
                if (replacements[index] is not null) return false;
            }
            return true;
        }
        for (var index = 0; index < instructions.Length; index++)
        {
            if (tests[index] is not { } test)
            {
                continue;
            }
            // A test needs a value on the stack, so no branch to one is a method's first instruction.
            foreach (var source in jumps.GetValueOrDefault(instructions[index].Offset) ?? [])
            {
                if (entries.GetValueOrDefault(instructions[source].Offset) == 0 && Free(source - 1, source) &&
                    Constant(instructions[source - 1]) is { } value)
                {
                    replacements[source - 1] = [];
                    replacements[source] = [Jump(instructions[source], test.Destination(value))];
                    changed = true;
                }
            }
            // A join others enter, fallen into from the instruction before it; a test is never first.
            if (entries.GetValueOrDefault(instructions[index].Offset) != 0 && Free(index - 1, index - 1))
            {
                var producer = instructions[index - 1];
                if (Constant(producer) is { } value)
                {
                    replacements[index - 1] = [Jump(producer, test.Destination(value))];
                    changed = true;
                }
                else if (Select(body, entries, entryStacks, index - 1) is not null)
                {
                    replacements[index - 1] = [producer, .. test.Copy(producer)];
                    changed = true;
                }
            }
        }
        if (!changed)
        {
            return body;
        }
        for (var index = 0; index < instructions.Length; index++)
        {
            replacements[index] ??= [instructions[index]];
        }
        // A copied test, or a condition computed beside the other value's test, can sit above what was on the stack.
        return RenumberedInstructions.Splice(body, replacements!) with { MaxStack = checked(body.MaxStack + 2) };
    }

    // The offsets of the blocks a back edge enters: blocks that dominate a predecessor.
    private HashSet<int> LoopHeaders(ControlFlowGraph graph)
    {
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var headers = new HashSet<int>();
        foreach (var block in graph.ReachableBlocks)
        {
            foreach (var successor in graph.Successors[block])
            {
                if (dominators.Dominates(successor, block))
                {
                    headers.Add(graph.Blocks[successor].StartOffset);
                }
            }
        }
        return headers;
    }

    // The select at index, when at least one of the int32 values it chooses between is a constant, and its values and
    // condition are computed from locals, arguments and constants, control entering them only at the first.
    private SelectOperands? Select(
        CilMethodBody body,
        IReadOnlyDictionary<int, int> entries,
        StackDictionary entryStacks,
        int index)
    {
        var instructions = body.Instructions;
        if (instructions[index].Operation != CilOperation.Select ||
            entries.GetValueOrDefault(instructions[index].Offset) != 0 ||
            // A select that falls into a test of an int32 chooses between int32s: an int32 meets no other kind at a join.
            !entryStacks.ContainsKey(instructions[index].Offset) ||
            OperandStart(body, entries, entryStacks, index) is not { } conditionStart ||
            entries.GetValueOrDefault(instructions[conditionStart].Offset) != 0 ||
            OperandStart(body, entries, entryStacks, conditionStart) is not { } whenFalseStart ||
            entries.GetValueOrDefault(instructions[whenFalseStart].Offset) != 0 ||
            OperandStart(body, entries, entryStacks, whenFalseStart) is not { } whenTrueStart)
        {
            return null;
        }
        Operand Value(int start, int end) => new(start, end, end - start == 1 ? Constant(instructions[start]) : null);
        var whenTrue = Value(whenTrueStart, whenFalseStart);
        var whenFalse = Value(whenFalseStart, conditionStart);
        return whenTrue.Constant is null && whenFalse.Constant is null
            ? null
            : new(whenTrue, whenFalse, conditionStart, index);
    }

    // Where the instructions computing the one value below end start: pure numbers only, entered only at the first.
    // Every value on a reachable stack has a producer, so the walk ends before the method's first instruction.
    private int? OperandStart(
        CilMethodBody body,
        IReadOnlyDictionary<int, int> entries,
        StackDictionary entryStacks,
        int end)
    {
        var instructions = body.Instructions;
        var needed = 1;
        for (var position = end - 1; end - position <= OperandInstructionLimit; position--)
        {
            var instruction = instructions[position];
            if (_effects.Read(body, instruction, entryStacks[instruction.Offset], divisor: null) is not { } effect)
            {
                return null;
            }
            needed += effect.Pops - 1;
            if (needed == 0)
            {
                return position;
            }
            if (entries.GetValueOrDefault(instruction.Offset) != 0)
            {
                return null;
            }
        }
        return null;
    }

    private static int? Constant(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } ? value : null;

    // The test that starts at index: constants and comparisons computed from the int32 on top of the stack, a few `br`s
    // on the way, then a branch on what they leave. Control enters it only at its first instruction and where each `br`
    // goes, none of which is a loop's header.
    private static TestBlock? Test(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilExceptionRegion> regions,
        IReadOnlyDictionary<int, int> entries,
        StackDictionary entryStacks,
        Dictionary<int, int> indices,
        HashSet<int> headers,
        int index)
    {
        var first = instructions[index];
        if (!entryStacks.TryGetValue(first.Offset, out var entry) || entry is not [.., CliValueKind.I4] ||
            headers.Contains(first.Offset))
        {
            return null;
        }
        var steps = new List<CilInstruction>();
        int? last = null;
        var depth = 1;
        var position = index;
        var hopped = false;
        var hops = 0;
        while (steps.Count <= OperandInstructionLimit)
        {
            var instruction = instructions[position];
            if (position != index && !hopped && entries.GetValueOrDefault(instruction.Offset) != 0)
            {
                return null;
            }
            hopped = false;
            switch (instruction.Operation)
            {
                case CilOperation.LoadInt32:
                    depth++;
                    break;
                case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
                    CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanSigned or
                    CilOperation.CompareLessThanUnsigned when depth >= 2:
                    depth--;
                    break;
                case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse when depth == 1:
                case var operation when Compares(operation) && depth == 2:
                    return FallsIntoATry(regions, instruction) ? null : new(index, last ?? position, steps, instruction);
                case CilOperation.Branch when hops < HopLimit && !headers.Contains(Target(instruction)):
                    last ??= position;
                    hops++;
                    position = indices[Target(instruction)];
                    hopped = true;
                    continue;
                default:
                    return null;
            }
            steps.Add(instruction);
            position++;
        }
        return null;
    }

    // Whether a try starts right past the branch, as one does after a test right before a try. Falling through is the
    // only way into a try, so a predecessor sent past the test by a branch would cross into it.
    private static bool FallsIntoATry(ImmutableArray<CilExceptionRegion> regions, CilInstruction branch) =>
        regions.Any(region => region.TryOffset == branch.NextOffset);

    private static bool Compares(CilOperation operation) =>
        operation is CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
            CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
            CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanOrEqualSigned or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned;

    private static int Target(CilInstruction branch) => ((CilOperand.BranchTarget)branch.Operand).Offset;

    private static CilInstruction Jump(CilInstruction source, int offset) =>
        source with { Operation = CilOperation.Branch, Operand = new CilOperand.BranchTarget(offset) };

    // The instructions [Start, End) that compute one value, and the value when it is a constant.
    private sealed record Operand(int Start, int End, int? Constant);

    // select(WhenTrue, WhenFalse, condition), the condition computed from ConditionStart up to the select at Index.
    private sealed record SelectOperands(Operand WhenTrue, Operand WhenFalse, int ConditionStart, int Index)
    {
        public int Start => WhenTrue.Start;
    }

    // A test at First: Steps (constants and comparisons) from the value, then Branch on what they leave. Last is the
    // last of its instructions in a row from First: Branch, or the first `br` on the way to it.
    private sealed record TestBlock(int First, int Last, IReadOnlyList<CilInstruction> Steps, CilInstruction Branch)
    {
        private int Target => ((CilOperand.BranchTarget)Branch.Operand).Offset;

        // Where the test goes for value: Branch's target when it branches, past Branch when not.
        public int Destination(int value) => Taken(value) ? Target : Branch.NextOffset;

        private bool Taken(int value)
        {
            var stack = new Stack<int>();
            stack.Push(value);
            foreach (var step in Steps)
            {
                if (step.Operand is CilOperand.ConstantI4 { Value: var constant })
                {
                    stack.Push(constant);
                    continue;
                }
                var right = stack.Pop();
                var left = stack.Pop();
                stack.Push(Compare(step.Operation, left, right) ? 1 : 0);
            }
            var top = stack.Pop();
            return Branch.Operation switch
            {
                CilOperation.BranchIfTrue => top != 0,
                CilOperation.BranchIfFalse => top == 0,
                _ => Compare(Branch.Operation, stack.Pop(), top),
            };
        }

        private static bool Compare(CilOperation operation, int left, int right) => operation switch
        {
            CilOperation.CompareEqual or CilOperation.BranchIfEqual => left == right,
            CilOperation.BranchIfNotEqual => left != right,
            CilOperation.CompareGreaterThanSigned or CilOperation.BranchIfGreaterThanSigned => left > right,
            CilOperation.BranchIfGreaterThanOrEqualSigned => left >= right,
            CilOperation.CompareLessThanSigned or CilOperation.BranchIfLessThanSigned => left < right,
            CilOperation.BranchIfLessThanOrEqualSigned => left <= right,
            CilOperation.CompareGreaterThanUnsigned or CilOperation.BranchIfGreaterThanUnsigned => (uint)left > (uint)right,
            CilOperation.BranchIfGreaterThanOrEqualUnsigned => (uint)left >= (uint)right,
            CilOperation.CompareLessThanUnsigned or CilOperation.BranchIfLessThanUnsigned => (uint)left < (uint)right,
            _ => (uint)left <= (uint)right,
        };

        // The test, then a branch past it, in place of source: a predecessor's own copy.
        public List<CilInstruction> Copy(CilInstruction source)
        {
            var copy = new List<CilInstruction>(Steps.Count + 2);
            foreach (var step in Steps)
            {
                copy.Add(source with { Operation = step.Operation, Operand = step.Operand });
            }
            copy.Add(source with { Operation = Branch.Operation, Operand = Branch.Operand });
            copy.Add(Jump(source, Branch.NextOffset));
            return copy;
        }

        // What the select and this test become. With two constants: a branch when both send the test the same way,
        // otherwise the condition and a branch on it. With one: the test of the other value and the condition combine
        // into the one branch the test had, `c | test(b)` for select(K, b, c) when K takes it, `!c & test(b)` when not
        // (and the same with the condition the other way round for select(a, K, c)), so no branch is added where the
        // select removed one.
        public List<CilInstruction> Decides(SelectOperands select, ImmutableArray<CilInstruction> instructions)
        {
            var source = instructions[select.Start];
            var after = instructions[Last].NextOffset;
            var decided = new List<CilInstruction>();
            void Add(CilOperation operation, CilOperand operand) =>
                decided.Add(source with { Operation = operation, Operand = operand });
            void Copy(int start, int end)
            {
                for (var position = start; position < end; position++)
                {
                    decided.Add(instructions[position]);
                }
            }
            void Close(int destination)
            {
                if (destination != after)
                {
                    decided.Add(Jump(source, destination));
                }
            }
            void Not()
            {
                Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
                Add(CilOperation.CompareEqual, new CilOperand.None());
            }
            if (select.WhenTrue.Constant is { } whenTrue && select.WhenFalse.Constant is { } whenFalse)
            {
                if (Taken(whenTrue) != Taken(whenFalse))
                {
                    Copy(select.ConditionStart, select.Index);
                    Add(Taken(whenTrue) ? CilOperation.BranchIfTrue : CilOperation.BranchIfFalse,
                        new CilOperand.BranchTarget(Target));
                    Close(Branch.NextOffset);
                    return decided;
                }
                Close(Destination(whenTrue));
                return decided;
            }
            Copy(select.ConditionStart, select.Index);
            Operand tested;
            bool joins;
            if (select.WhenTrue.Constant is { } constant)
            {
                tested = select.WhenFalse;
                joins = Taken(constant);
                if (!joins) Not();
            }
            else
            {
                // Select only matches a select with a constant.
                tested = select.WhenTrue;
                joins = Taken(select.WhenFalse.Constant!.Value);
                if (joins)
                {
                    Not();
                }
                else
                {
                    // The condition may be any nonzero value; `and` needs it as 1.
                    Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(0));
                    Add(CilOperation.CompareGreaterThanUnsigned, new CilOperand.None());
                }
            }
            Copy(tested.Start, tested.End);
            foreach (var step in Steps)
            {
                Add(step.Operation, step.Operand);
            }
            foreach (var (operation, negated) in Predicate(Branch.Operation))
            {
                Add(operation, operation == CilOperation.LoadInt32 ? new CilOperand.ConstantI4(0) : new CilOperand.None());
                if (negated) Not();
            }
            Add(joins ? CilOperation.BitwiseOr : CilOperation.BitwiseAnd, new CilOperand.None());
            Add(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(Target));
            Close(Branch.NextOffset);
            return decided;
        }

        // The comparison that leaves 1 where a branch would branch and 0 where not, and whether it is the negation of
        // that comparison's result.
        private static IEnumerable<(CilOperation Operation, bool Negated)> Predicate(CilOperation branch) => branch switch
        {
            CilOperation.BranchIfTrue => [(CilOperation.LoadInt32, false), (CilOperation.CompareGreaterThanUnsigned, false)],
            CilOperation.BranchIfFalse => [(CilOperation.LoadInt32, false), (CilOperation.CompareEqual, false)],
            CilOperation.BranchIfEqual => [(CilOperation.CompareEqual, false)],
            CilOperation.BranchIfNotEqual => [(CilOperation.CompareEqual, true)],
            CilOperation.BranchIfGreaterThanSigned => [(CilOperation.CompareGreaterThanSigned, false)],
            CilOperation.BranchIfGreaterThanOrEqualSigned => [(CilOperation.CompareLessThanSigned, true)],
            CilOperation.BranchIfLessThanSigned => [(CilOperation.CompareLessThanSigned, false)],
            CilOperation.BranchIfLessThanOrEqualSigned => [(CilOperation.CompareGreaterThanSigned, true)],
            CilOperation.BranchIfGreaterThanUnsigned => [(CilOperation.CompareGreaterThanUnsigned, false)],
            CilOperation.BranchIfGreaterThanOrEqualUnsigned => [(CilOperation.CompareLessThanUnsigned, true)],
            CilOperation.BranchIfLessThanUnsigned => [(CilOperation.CompareLessThanUnsigned, false)],
            _ => [(CilOperation.CompareGreaterThanUnsigned, true)],
        };
    }
}
