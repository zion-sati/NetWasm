// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal interface ILoopElementRangePlanner
{
    // What a test ahead of each loop would prove of its element accesses' ranges, by the loop's head.
    IReadOnlyDictionary<int, LoopElementRanges> Plan(ValidatedControlFlowGraph controlFlow, IReadOnlyList<CountedLoopSpan> loops);
}

// A loop entered by the jump just before Head into its condition at Condition, Back its branch back to Head; OnlyJump:
// nothing else enters it.
internal readonly record struct CountedLoopSpan(int Head, int Condition, int Back, bool OnlyJump);

// What a test ahead of a loop proves of its element accesses: Failure pushes 1 where an access could fall outside its
// array, the stack Stack deep at most, once each of Arrays (the arrays whose lengths it reads) is shown not null ahead of
// it; Marks holds, by instruction index, what follows that instruction in the loop's copy.
internal sealed record LoopElementRanges(
    ImmutableArray<CilInstruction> Failure,
    int Stack,
    ImmutableArray<(bool IsArgument, int Index)> Arrays,
    ImmutableDictionary<int, ImmutableArray<CilInstruction>> Marks);

// A counted loop (a condition a reader reads, IByRefLoopConditionReader) whose counter, an int local nothing takes the
// address of, only its update stores in the loop, and whose condition reads constants, array lengths and locals and
// arguments the loop leaves alone, sees its counter in a range at its body's reads. Its element accesses at the counter
// plus a constant, of arrays in locals and arguments the loop leaves alone, that the bounds proof does not prove
// (ICountedElementAccessFinder), lie in their arrays on every iteration where a test of that range ahead of the loop
// passes (IElementRangeTestWriter), so a copy of the loop behind the test marks their indexes (IElementIndexMarker) and
// the bounds proof proves them. A loop the loop holds rides along where its counter starts at a constant just before
// its jump, nothing else enters it, and its condition reads only what the outer loop leaves alone: its range is the
// same on every entry, tested once ahead of the outer loop. Accesses are found once per body and each loop looks up its
// own by binary search, so the work is the body plus each loop's accesses and the loops it holds, which the callers'
// copy budget bounds.
internal sealed class LoopElementRangePlanner(
    IStackValueOriginAnalysis origins,
    ICountedElementAccessFinder accesses,
    IArrayBoundsCheckEliminationPlanner bounds,
    IByRefLoopConditionReader conditions,
    IElementRangeTestWriter tests,
    IElementIndexMarker marks) : ILoopElementRangePlanner
{
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly ICountedElementAccessFinder _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IArrayBoundsCheckEliminationPlanner _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));
    private readonly IByRefLoopConditionReader _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
    private readonly IElementRangeTestWriter _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IElementIndexMarker _marks = marks ?? throw new ArgumentNullException(nameof(marks));

    // A loop's counter range and where its accesses are: the condition, the constant its counter starts at on every
    // entry where it rides along with a loop holding it, and the arrays its condition reads the lengths of.
    private sealed record Counted(ByRefLoopCondition Condition, int? Initial, HashSet<(bool, int)> Lengths);

    public IReadOnlyDictionary<int, LoopElementRanges> Plan(ValidatedControlFlowGraph controlFlow, IReadOnlyList<CountedLoopSpan> loops)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(loops);
        var body = controlFlow.Graph.MethodBody;
        var instructions = body.Instructions;
        if (loops.Count == 0) return ImmutableDictionary<int, LoopElementRanges>.Empty;
        var found = _accesses.Find(controlFlow, _origins.Analyze(controlFlow));
        if (found.IsEmpty) return ImmutableDictionary<int, LoopElementRanges>.Empty;
        var proven = _bounds.Plan(controlFlow);
        var open = found.Where(access => !proven.Contains(instructions[access.Access].Offset)).ToList();
        if (open.Count == 0) return ImmutableDictionary<int, LoopElementRanges>.Empty;

        var exposed = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => (instruction.Operation == CilOperation.LoadArgumentAddress, ((CilOperand.Index)instruction.Operand).Value))
            .ToHashSet();
        var stores = new Dictionary<(bool, int), List<int>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (Stored(instructions[index]) is not { } slot) continue;
            if (!stores.TryGetValue(slot, out var at)) stores[slot] = at = [];
            at.Add(index);
        }
        // A body holds no switch (decoding lowers one to branches), so branches name every target.
        var targets = new HashSet<int>();
        foreach (var instruction in instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget { Offset: var target }) targets.Add(target);
        }
        bool StoredIn((bool, int) slot, int first, int last) =>
            stores.TryGetValue(slot, out var at) && FirstAtOrAfter(at, first) is var next && next < at.Count && at[next] <= last;

        var sorted = loops.OrderBy(static loop => loop.Head).ToList();
        var planned = new Dictionary<int, LoopElementRanges>();
        foreach (var loop in sorted)
        {
            var parts = new List<ElementRangeTest>();
            var arrays = new HashSet<(bool, int)>();
            var marked = ImmutableDictionary.CreateBuilder<int, ImmutableArray<CilInstruction>>();
            Cover(loop, null);
            // The loops it holds, by binary search on their heads.
            for (var at = FirstHeadAfter(sorted, loop.Head); at < sorted.Count && sorted[at].Head < loop.Back; at++)
            {
                if (sorted[at].Back < loop.Back) Cover(sorted[at], loop);
            }
            if (parts.Count == 0) continue;
            var failure = ImmutableArray.CreateBuilder<CilInstruction>();
            var stack = 0;
            foreach (var part in parts)
            {
                stack = Math.Max(stack, part.Stack + (failure.Count == 0 ? 0 : 1));
                var first = failure.Count == 0;
                failure.AddRange(part.Failure);
                if (!first) failure.Add(new CilInstruction(0, 1, CilOperation.BitwiseOr, new CilOperand.None()));
            }
            planned[loop.Head] = new LoopElementRanges(failure.ToImmutable(), stack,
                [.. arrays.OrderBy(static array => array.Item1).ThenBy(static array => array.Item2)], marked.ToImmutable());

            // The accesses of one loop, the loop itself or one it holds (riding along with outer), in its counter's range.
            void Cover(CountedLoopSpan covered, CountedLoopSpan? outer)
            {
                var (first, last) = outer is { } holding ? (holding.Head, holding.Back) : (covered.Head, covered.Back);
                if (Read(body, covered, first, last, outer is not null, exposed, StoredIn, targets) is not { } counted) return;
                var range = counted.Condition;
                var runs = new Dictionary<(bool, int), (CilInstruction Load, int Min, int Max)>();
                for (var index = FirstAccessAtOrAfter(open, covered.Head); index < open.Count && open[index].Access <= covered.Back; index++)
                {
                    var access = open[index];
                    if (access.Counter != range.Counter || access.CounterLoad < range.ReadsFrom || access.CounterLoad >= range.ReadsTo ||
                        Loaded(instructions[access.ArrayLoad]) is not { } array || exposed.Contains(array) || StoredIn(array, first, last) ||
                        marked.ContainsKey(access.IndexEnd))
                    {
                        continue;
                    }
                    runs[array] = runs.TryGetValue(array, out var run)
                        ? (run.Load, Math.Min(run.Min, access.Offset), Math.Max(run.Max, access.Offset))
                        : (instructions[access.ArrayLoad], access.Offset, access.Offset);
                    marked[access.IndexEnd] = _marks.Mark(instructions[access.ArrayLoad], access.Element);
                }
                if (runs.Count == 0) return;
                parts.Add(_tests.Write(range, counted.Initial,
                    [.. runs.OrderBy(static run => run.Key.Item1).ThenBy(static run => run.Key.Item2)
                        .Select(static run => new ElementRun(run.Value.Load, run.Value.Min, run.Value.Max))]));
                arrays.UnionWith(runs.Keys);
                arrays.UnionWith(counted.Lengths);
            }
        }
        return planned;
    }

    // The loop's counter range, where its counter is an int local nothing takes the address of that only its update
    // stores from first to last (and, riding along, the constant it starts at just before its jump), and its condition
    // reads only what nothing stores there.
    private Counted? Read(
        CilMethodBody body, CountedLoopSpan loop, int first, int last, bool ridesAlong, HashSet<(bool, int)> exposed,
        Func<(bool, int), int, int, bool> storedIn, HashSet<int> targets)
    {
        var instructions = body.Instructions;
        if (_conditions.Read(new ByRefLoop(body, loop.Head, loop.Condition, loop.Back, targets)) is not { } condition ||
            body.Locals[condition.Counter] != CliValueKind.I4 || exposed.Contains((false, condition.Counter)))
        {
            return null;
        }
        var counter = (false, condition.Counter);
        int? initial = null;
        if (ridesAlong)
        {
            // `ldc.i4 C; stloc counter` just before the jump, which no branch enters, and nothing else into the loop.
            var store = loop.Head - 2;
            if (!loop.OnlyJump || store < 1 ||
                instructions[store] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } ||
                stored != condition.Counter ||
                instructions[store - 1] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var start } } ||
                targets.Contains(instructions[store].Offset) || targets.Contains(instructions[loop.Head - 1].Offset) ||
                storedIn(counter, first, store - 1) || storedIn(counter, store + 1, condition.UpdateTo - 1))
            {
                return null;
            }
            initial = start;
        }
        else if (storedIn(counter, first, condition.UpdateTo - 1))
        {
            return null;
        }
        if (storedIn(counter, condition.UpdateTo + 1, last)) return null;
        var lengths = new HashSet<(bool, int)>();
        // The bound itself never reads the counter; the range's bases read its value on entry.
        ImmutableArray<CilInstruction>[] expressions = [condition.Bound, condition.LowestBase, condition.HighestBase, condition.Failure];
        for (var part = 0; part < expressions.Length; part++)
        {
            var expression = expressions[part];
            for (var index = 0; index < expression.Length; index++)
            {
                var instruction = expression[index];
                switch (instruction.Operation)
                {
                    case CilOperation.Nop or CilOperation.LoadInt32 or CilOperation.ConvertInt32 or CilOperation.Add or
                        CilOperation.Subtract or CilOperation.CompareLessThanSigned or CilOperation.CompareGreaterThanSigned:
                        continue;
                    case CilOperation.LoadLocal or CilOperation.LoadArgument:
                        var slot = Loaded(instruction)!.Value;
                        if (slot == counter && part != 0 ||
                            !exposed.Contains(slot) && !storedIn(slot, first, last))
                        {
                            continue;
                        }
                        return null;
                    case CilOperation.LoadArrayLength when index > 0 && Loaded(expression[index - 1]) is { } array:
                        lengths.Add(array);
                        continue;
                    default:
                        return null;
                }
            }
        }
        return new Counted(condition, initial, lengths);
    }

    private static (bool, int)? Loaded(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };

    private static (bool, int)? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } => (false, local),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index { Value: var argument } } => (true, argument),
        _ => null,
    };

    // The first index of a sorted list whose entry is value or more (the list's length where none is).
    private static int FirstAtOrAfter(List<int> sorted, int value)
    {
        var low = 0;
        var high = sorted.Count;
        while (low < high)
        {
            var middle = (low + high) >>> 1;
            if (sorted[middle] < value) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    private static int FirstAccessAtOrAfter(List<CountedElementAccess> accesses, int index)
    {
        var (low, high) = (0, accesses.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (accesses[middle].Access < index) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    private static int FirstHeadAfter(List<CountedLoopSpan> loops, int head)
    {
        var (low, high) = (0, loops.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (loops[middle].Head <= head) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
