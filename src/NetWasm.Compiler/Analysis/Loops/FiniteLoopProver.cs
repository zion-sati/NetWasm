// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IFiniteLoopProver
{
    // Whether each run of the loop's own iterations ends; the loops inside it are proven on their own. The method's
    // compared ranges are asked for only by a <= or >= test whose bound is not a constant.
    bool Finishes(LoopMethod method, NaturalLoop loop, IComparedValueRanges ranges);
}

// A loop finishes when one counter test ends it: a branch, once per iteration, out of the loop on a comparison of a
// counter, a local or argument, with a value the loop does not change or with zero (brtrue or brfalse of the counter
// alone), where the counter changes by one, once per iteration, and nowhere else in the loop. Its values at the test are then consecutive, wrapping at the ends of its range, so it
// takes every value of its width in turn and reaches one the comparison lets out: i < n, i > n, i != n and i == n
// each fail at some value whatever n is; i <= n fails unless n is the largest value, and i >= n unless it is the
// smallest, which a constant n settles, or the range n holds at the test when it leaves that value out (Trap's
// `i <= n - 1` inside `for (n = 10; n <= 15; n++)`). A constant is an ldc, or an ldc.i4 a conversion widens, as C# writes a
// long's 1 (`ldc.i4.1; conv.i8`). The counter is declared a 32- or 64-bit or native integer: a narrower one
// stores a truncated value and so never reaches the values past its own range, and `this` or a parameter passed by
// reference holds no integer at all. A block runs once per iteration when
// it is in no loop inside this one and every path around the loop passes it: it dominates each block that jumps back
// to the header, which is to say their nearest common dominator. The bound is a constant, a local or argument the loop
// never writes, or a static field, which a loop the eliminator removes never writes. Counting this way may take 2^64
// iterations; any finite count makes the end certain, which is what LLVM's loop deletion asks of a loop it removes.
// The exit test reader reads each exiting block's comparison, the step reader the counter's store, the slot reader
// the counter and the bound and the constant reader a constant bound; this class decides whether they make the loop
// finish.
//
// Cost: one walk of the loop's blocks, then constant work for each test: the step reader asks the body's producer
// table, which one walk of the whole body fills once.
internal sealed class FiniteLoopProver(
    ILoopWriteSummarizer writes, ILoopExitTestReader tests, ICounterStepReader steps, IIntegerConstantReader constants,
    ISlotAccessReader slots, ISlotDeclaredTypeReader declaredTypes) : IFiniteLoopProver
{
    private readonly ILoopWriteSummarizer _writes = writes ?? throw new ArgumentNullException(nameof(writes));
    private readonly ILoopExitTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly ICounterStepReader _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private readonly IIntegerConstantReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly ISlotDeclaredTypeReader _declaredTypes = declaredTypes ?? throw new ArgumentNullException(nameof(declaredTypes));

    public bool Finishes(LoopMethod method, NaturalLoop loop, IComparedValueRanges ranges)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(ranges);
        var graph = method.Graph;
        var instructions = method.Body.Instructions;
        var writes = _writes.Summarize(method, loop);
        var exits = new List<int>();
        int? latches = null;
        foreach (var block in loop.Blocks)
        {
            if (graph.Successors[block].Contains(loop.Header)) latches = Common(method.Dominators, latches, block);
            if (graph.Successors[block].Any(successor => !loop.Blocks.Contains(successor))) exits.Add(block);
        }
        if (latches is not { } common) return false;
        bool OncePerIteration(int block) => !loop.NestedBlocks.Contains(block) && method.Dominators.Dominates(block, common);
        foreach (var block in exits)
        {
            if (!OncePerIteration(block) || _tests.Read(method, loop.Blocks, block) is not { } test) continue;
            foreach (var (counter, bound, relation) in Counters(instructions, test))
            {
                if (writes.Stores.TryGetValue(counter, out var store) && store.Count == 1 &&
                    !writes.Addressed.Contains(counter) &&
                    Nullable.Equals(_steps.Read(method.Producers, method.BlockStarts[store.Block], store.Last)?.Slot, counter) &&
                    OncePerIteration(store.Block) && _declaredTypes.Read(method.Body, counter) is { } type &&
                    FullWidth(type) is { } kind &&
                    Ends(relation, test, kind, instructions, bound, ranges) &&
                    (bound is not { } at || Invariant(writes, instructions[at])))
                {
                    return true;
                }
            }
        }
        return false;
    }

    // The nearest block dominating both, walking up from the one found so far: it only ever moves up, so all the
    // latches together walk the dominator tree's depth once. The entry dominates every reachable block, so the walk
    // stops there at the latest.
    private static int Common(DominatorTree dominators, int? found, int block)
    {
        if (found is not { } common) return block;
        while (!dominators.Dominates(common, block)) common = dominators.ImmediateDominator(common)!.Value;
        return common;
    }

    private static ComparisonRelation Swapped(ComparisonRelation relation) => relation switch
    {
        ComparisonRelation.Less => ComparisonRelation.Greater,
        ComparisonRelation.Greater => ComparisonRelation.Less,
        ComparisonRelation.LessOrEqual => ComparisonRelation.GreaterOrEqual,
        ComparisonRelation.GreaterOrEqual => ComparisonRelation.LessOrEqual,
        _ => relation,
    };

    // Each reading of the test as a counter, the bound's instruction (none for zero) and the relation with the counter
    // on the left: one operand is a load of a local or argument, the other a load of a bound, and each pushes its value
    // alone.
    private IEnumerable<(Slot Counter, int? Bound, ComparisonRelation Relation)> Counters(
        ImmutableArray<CilInstruction> instructions, LoopExitTest test)
    {
        if (Loaded(instructions[test.Left]) is { } left && (test.Right is not { } bound || Bound(instructions, bound)))
        {
            yield return (left, test.Right, test.Relation);
        }
        if (test.Right is { } right && Loaded(instructions[right]) is { } counter && Bound(instructions, test.Left))
        {
            yield return (counter, test.Left, Swapped(test.Relation));
        }
    }

    private Slot? Loaded(CilInstruction instruction) =>
        _slots.Read(instruction) is { Kind: SlotAccessKind.Load, Slot: var slot } ? slot : null;

    private bool Bound(ImmutableArray<CilInstruction> instructions, int last) =>
        instructions[last].Operation is CilOperation.LoadLocal or CilOperation.LoadArgument or CilOperation.LoadStaticField ||
        _constants.Read(instructions, last) is not null;

    // The counter's stack kind, when its declared type takes every value of that kind.
    private static CliValueKind? FullWidth(CliTypeIdentity type) => type.CanonicalName switch
    {
        "primitive:i4" or "primitive:u4" => CliValueKind.I4,
        "primitive:i8" or "primitive:u8" => CliValueKind.I8,
        "primitive:nativeint" or "primitive:nativeuint" => CliValueKind.NativeInt,
        _ => null,
    };

    // Whether the counter, taking every value of its width in turn, reaches one where the loop leaves: any bound lets
    // it out of <, >, != and ==, and one other than the value it never passes lets it out of <= and >=. A test against
    // zero reads only == or !=, so a <= or >= test has a bound and two operands, which end at test.Right, so the
    // instruction after it compares them. A constant bound is an ldc or an ldc.i4
    // widened: valid IL compares a 64-bit counter only with a 64-bit value, and an int32 counter with an int32 or a
    // native int, which an ldc.i4 widened keeps in int32's range, so the comparison ends as an int32 one would.
    private bool Ends(ComparisonRelation relation, LoopExitTest test, CliValueKind kind, ImmutableArray<CilInstruction> instructions,
        int? bound, IComparedValueRanges ranges)
    {
        if (relation is not (ComparisonRelation.LessOrEqual or ComparisonRelation.GreaterOrEqual)) return true;
        if (Last(relation, test.Unsigned, kind) is not { } last) return false;
        var at = bound!.Value;
        if (_constants.Read(instructions, at) is { } constant) return constant.Value != last;
        var compared = test.Right!.Value;
        return ranges.Find(compared + 1) is var (left, right) && !(at == compared ? right : left).Contains(last);
    }

    // The value a counter of the kind never passes going up (<=) or down (>=), as the comparison reads it: the largest
    // or smallest 32- or 64-bit integer, or unsigned the one of all ones (-1) or 0; a native int's width is the target's,
    // so it has none here.
    private static long? Last(ComparisonRelation relation, bool unsigned, CliValueKind kind) => (relation, unsigned, kind) switch
    {
        (_, _, not (CliValueKind.I4 or CliValueKind.I8)) => null,
        (ComparisonRelation.LessOrEqual, true, _) => -1,
        (ComparisonRelation.GreaterOrEqual, true, _) => 0,
        (ComparisonRelation.LessOrEqual, false, CliValueKind.I4) => int.MaxValue,
        (ComparisonRelation.LessOrEqual, false, _) => long.MaxValue,
        (ComparisonRelation.GreaterOrEqual, false, CliValueKind.I4) => int.MinValue,
        _ => long.MinValue,
    };


    // Whether the loop leaves the bound's value alone: a local or argument it never stores or takes the address of.
    private bool Invariant(LoopWrites writes, CilInstruction bound) =>
        Loaded(bound) is not { } slot || !writes.Stores.ContainsKey(slot) && !writes.Addressed.Contains(slot);
}
