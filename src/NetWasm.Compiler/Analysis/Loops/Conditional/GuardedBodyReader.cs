// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseNodes;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The body parser reads bodies of statements without a condition, so it gets this body as one: a statement for each condition,
// which folds the two operands it compares into a local of its own, and the statements that matching iterations run. The
// parser then answers for all of it as it does for any body: what each value is, that nothing stores or throws and that
// every span index is checked. So a later condition is one that an iteration may as well test when an earlier one fails.
//
// An unsigned comparison becomes a signed one of the operands with their sign bits flipped.
internal sealed class GuardedBodyReader(
    ILoopGuardFinder guards,
    IGuardStatementWriter conditions,
    IAdditionMarker additions,
    IElementwiseBodyParser parser,
    IUncertainReadFinder reads,
    ILaneFoldSelector lanes) : IGuardedBodyReader
{
    private readonly ILoopGuardFinder _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IGuardStatementWriter _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
    private readonly IAdditionMarker _additions = additions ?? throw new ArgumentNullException(nameof(additions));
    private readonly IElementwiseBodyParser _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    private readonly IUncertainReadFinder _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    private readonly ILaneFoldSelector _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public GuardedBody? Read(ElementwiseLoopHeader loop, ImmutableArray<CliValueKind> locals)
    {
        ArgumentNullException.ThrowIfNull(loop);
        if (_guards.Find(loop) is not { } guards) return null;
        var written = _conditions.Write(loop.Body, guards.Tests);
        var (first, last) = (guards.Tests[0].Branch, guards.Tests[^1].Branch);
        var matching = _additions.Mark(guards.Exits ? [] : loop.Body.AsSpan(last + 1));
        if (_parser.Parse([.. written.Statements, .. matching.Statements], loop.Counter, [.. loop.Written, .. written.Locals]) is not { Stores.Count: 0 } parsed ||
            Compared(parsed.Folds, written.Locals) is not { } operands)
        {
            return null;
        }
        var folds = parsed.Folds[operands.Count..];
        if (!guards.Exits && folds.Count == 0) return null;
        // What an iteration writes behind the first condition is not the last iteration's to leave behind.
        foreach (var local in Stored(loop.Body.AsSpan(first..(guards.Exits ? last : loop.Body.Length))))
        {
            if (parsed.Copies.Remove(local, out var copied)) parsed.Values.Add(local, copied);
            if (parsed.Aliases.Remove(local, out var alias)) parsed.Values.Add(local, alias);
        }
        if (_lanes.Select(parsed, folds, operands, matching.Additions, locals) is not var (kind, guarded)) return null;
        return new GuardedBody(
            [.. operands.Zip(written.Comparisons, (compared, comparison) => Comparison(compared, comparison.Test, kind))],
            guarded,
            parsed.Copies, parsed.Aliases, parsed.Checks, kind, guards.Exits ? loop.Body[last].Offset : loop.Body[^1].NextOffset, parsed.Values)
        {
            // Only some iterations get to the second condition.
            Uncertain = _reads.Find(Stored(loop.Body.AsSpan(0, first)).SelectMany(local => Held(parsed, local)).Concat(operands.Take(written.Always)),
                [.. operands.Skip(written.Always), .. folds.Select(static fold => fold.Value), .. parsed.Copies.Values, .. parsed.Values.Values],
                guards.Exits || guarded.Any(static fold => fold.Checked)),
        };
    }

    // The conditions' folds come first and in order, unless a statement between two of them folds too, which only some of the
    // conditions guard.
    private static List<Binary>? Compared(List<Fold> folds, IReadOnlyList<int> locals)
    {
        var operands = new List<Binary>();
        foreach (var local in locals)
        {
            if (folds.ElementAtOrDefault(operands.Count) is not { Value: Binary { Operation: CilOperation.Subtract } compared } fold || fold.Local != local) return null;
            operands.Add(compared);
        }
        return operands;
    }

    private static int[] Stored(ReadOnlySpan<CilInstruction> code)
    {
        var locals = new List<int>();
        foreach (var instruction in code)
        {
            if (instruction is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }) locals.Add(local);
        }
        return [.. locals];
    }

    // What a local the iteration writes holds, when that has elements.
    private static IEnumerable<ElementwiseNode> Held(ElementwiseBody body, int local)
    {
        if (body.Copies.TryGetValue(local, out var copy)) yield return copy;
        if (body.Values.TryGetValue(local, out var value)) yield return value;
    }

    private static LaneComparison Comparison(Binary operands, ComparisonTest test, CliValueKind kind)
    {
        var integers = kind is CliValueKind.I4 or CliValueKind.I8;
        var signs = test.UnsignedIntegers && integers;
        // Integers are always ordered, and the direct comparison is one instruction where the opposite's complement is four.
        return new LaneComparison(test.Relation, test.Unordered && !integers,
            signs ? SignFlipped(operands.Left, kind) : operands.Left, signs ? SignFlipped(operands.Right, kind) : operands.Right);
    }

    private static ElementwiseNode SignFlipped(ElementwiseNode value, CliValueKind kind) => Combine(CilOperation.BitwiseXor, value,
        kind == CliValueKind.I4
            ? new Linear(0, int.MinValue)
            : new Invariant([Instruction(CilOperation.LoadInt64, new CilOperand.ConstantI8(long.MinValue))], CliValueKind.I8))!;
}
