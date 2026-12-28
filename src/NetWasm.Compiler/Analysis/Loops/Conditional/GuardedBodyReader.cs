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

// The body parser reads bodies of statements without a condition, so it gets this body as one: the condition's operands,
// subtracted, are added to a local the method does not have, and the statements that matching iterations run follow. The
// parser then answers for all of it as it does for any body (what each value is, that nothing stores or throws and that
// every span index is checked), and the added local's fold holds the two operands.
//
// An unsigned comparison becomes a signed one of the operands with their sign bits flipped.
internal sealed class GuardedBodyReader(
    ILoopGuardFinder guards,
    IGuardComparisonReader comparisons,
    IAdditionMarker additions,
    IElementwiseBodyParser parser,
    IUncertainReadFinder reads,
    ILaneFoldSelector lanes) : IGuardedBodyReader
{
    // No local has this index, nor the one the parser takes for no walking reference.
    private const int ConditionLocal = -2;

    private readonly ILoopGuardFinder _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IGuardComparisonReader _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IAdditionMarker _additions = additions ?? throw new ArgumentNullException(nameof(additions));
    private readonly IElementwiseBodyParser _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    private readonly IUncertainReadFinder _reads = reads ?? throw new ArgumentNullException(nameof(reads));
    private readonly ILaneFoldSelector _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public GuardedBody? Read(ElementwiseLoopHeader loop, ImmutableArray<CliValueKind> locals)
    {
        ArgumentNullException.ThrowIfNull(loop);
        if (_guards.Find(loop) is not { } guard) return null;
        var comparison = _comparisons.Read(loop.Body, guard);
        var body = new List<CilInstruction> { Local(CilOperation.LoadLocal) };
        body.AddRange(loop.Body.AsSpan(0, comparison.Length));
        if (comparison.AgainstZero) body.Add(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
        body.Add(Instruction(CilOperation.Subtract, new CilOperand.None()));
        body.Add(Instruction(CilOperation.Add, new CilOperand.None()));
        body.Add(Local(CilOperation.StoreLocal));
        var matching = _additions.Mark(guard.Exits ? [] : loop.Body.AsSpan(guard.Branch + 1));
        body.AddRange(matching.Statements);

        if (_parser.Parse([.. body], loop.Counter, [.. loop.Written, ConditionLocal]) is not { Stores.Count: 0 } parsed ||
            parsed.Folds is not [{ Local: ConditionLocal, Value: Binary { Operation: CilOperation.Subtract } operands }, .. var folds] ||
            !guard.Exits && folds.Count == 0)
        {
            return null;
        }
        // A copy only matching iterations make is not the last iteration's to leave behind.
        foreach (var instruction in guard.Exits ? [] : loop.Body.Skip(guard.Branch))
        {
            if (instruction is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }) continue;
            if (parsed.Copies.Remove(local, out var copied)) parsed.Values.Add(local, copied);
            if (parsed.Aliases.Remove(local, out var alias)) parsed.Values.Add(local, alias);
        }
        if (_lanes.Select(parsed, folds, [operands], matching.Additions, locals) is not var (kind, guarded)) return null;
        var ahead = loop.Body.Take(guard.Branch).Where(static instruction => instruction.Operation == CilOperation.StoreLocal)
            .SelectMany(store => Held(parsed, ((CilOperand.Index)store.Operand).Value));
        var integers = kind is CliValueKind.I4 or CliValueKind.I8;
        var signs = comparison.UnsignedIntegers && integers;
        return new GuardedBody(
            // Integers are always ordered, and the direct comparison is one instruction where the opposite's complement is four.
            new LaneComparison(comparison.Relation, comparison.Unordered && !integers,
                signs ? SignFlipped(operands.Left, kind) : operands.Left, signs ? SignFlipped(operands.Right, kind) : operands.Right),
            guarded,
            parsed.Copies, parsed.Aliases, parsed.Checks, kind, guard.Exits ? loop.Body[guard.Branch].Offset : loop.Body[^1].NextOffset, parsed.Values)
        {
            Uncertain = _reads.Find([.. ahead, operands],
                [.. folds.Select(static fold => fold.Value), .. parsed.Copies.Values, .. parsed.Values.Values],
                guard.Exits || guarded.Any(static fold => fold.Checked)),
        };
    }

    // What a local the iteration writes holds, when that may have elements.
    private static IEnumerable<ElementwiseNode> Held(ElementwiseBody body, int local)
    {
        if (body.Copies.TryGetValue(local, out var copy)) yield return copy;
        if (body.Values.TryGetValue(local, out var value)) yield return value;
    }

    private static ElementwiseNode SignFlipped(ElementwiseNode value, CliValueKind kind) => Combine(CilOperation.BitwiseXor, value,
        kind == CliValueKind.I4
            ? new Linear(0, int.MinValue)
            : new Invariant([Instruction(CilOperation.LoadInt64, new CilOperand.ConstantI8(long.MinValue))], CliValueKind.I8))!;

    private static CilInstruction Local(CilOperation operation) => Instruction(operation, new CilOperand.Index(ConditionLocal));
}
