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
// A checked addition goes to the parser as a plain one, and a sign extension of what it adds, or a checked multiplication of
// it by a constant, not at all; each stays marked on the fold. An unsigned comparison becomes a signed one of the operands
// with their sign bits flipped.
internal sealed class GuardedBodyReader(
    ILoopGuardFinder guards,
    IGuardComparisonReader comparisons,
    IElementwiseBodyParser parser,
    IElementwiseLaneSupportDecider lanes) : IGuardedBodyReader
{
    // No local has this index, nor the one the parser takes for no walking reference.
    private const int ConditionLocal = -2;

    private readonly ILoopGuardFinder _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly IGuardComparisonReader _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly IElementwiseBodyParser _parser = parser ?? throw new ArgumentNullException(nameof(parser));
    private readonly IElementwiseLaneSupportDecider _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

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
        var additions = new Dictionary<int, Addition>();
        if (!guard.Exits) Append(body, loop.Body.AsSpan(guard.Branch + 1), additions);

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
        var values = folds.Select(static fold => fold.Value).Append(operands).Concat(parsed.Values.Values).ToArray();
        if (values.SelectMany(Elements).Select(static element => Lane(element.Type)).Concat(parsed.Copies.Values.Select(static copy => Lane(copy.Type)))
                .Distinct().ToArray() is not [var kind] ||
            kind == CliValueKind.Unknown || !values.All(value => _lanes.Decide(value, kind)))
        {
            return null;
        }
        var integers = kind is CliValueKind.I4 or CliValueKind.I8;
        var signs = comparison.UnsignedIntegers && integers;
        var guarded = folds.Select(fold => Guarded(fold, additions)).ToList();
        if (guarded.Any(fold => !Folds(fold, kind, locals))) return null;
        return new GuardedBody(
            // Integers are always ordered, and the direct comparison is one instruction where the opposite's complement is four.
            new LaneComparison(comparison.Relation, comparison.Unordered && !integers,
                signs ? SignFlipped(operands.Left, kind) : operands.Left, signs ? SignFlipped(operands.Right, kind) : operands.Right),
            guarded,
            parsed.Copies, parsed.Aliases, parsed.Checks, kind, guard.Exits ? loop.Body[guard.Branch].Offset : loop.Body[^1].NextOffset, parsed.Values);
    }

    // 32-bit lanes fold into an int, or by a plain addition of their sign extension into a long. A lane that does not match
    // folds 0, which an and does not leave as it was.
    private static bool Folds(GuardedFold guarded, CliValueKind kind, ImmutableArray<CliValueKind> locals) =>
        kind == CliValueKind.I4 && guarded.Fold.Operation != CilOperation.BitwiseAnd &&
        locals[guarded.Fold.Local] == (guarded.Widens ? CliValueKind.I8 : CliValueKind.I4);

    // The parser takes one fold of a local, so each has at most one addition.
    private static GuardedFold Guarded(Fold fold, Dictionary<int, Addition> additions) =>
        additions.TryGetValue(fold.Local, out var addition)
            ? new GuardedFold(fold, addition.Checked, addition.Widens, addition.Factor)
            : new GuardedFold(fold, Checked: false, Widens: false, Factor: 1);

    // The statements, with x = checked(x + value * factor) and x = x + (long)value both as x = x + value.
    private static void Append(List<CilInstruction> body, ReadOnlySpan<CilInstruction> statements, Dictionary<int, Addition> additions)
    {
        for (var index = 0; index < statements.Length; index++)
        {
            // In x = checked(value + x * factor) the factor is not the value's, and the parser takes no multiplication left in.
            if (ReadAddition(statements[index..]) is { } addition && !(addition.Factor != 1 && EndsLoading(body, addition.Local)))
            {
                additions[addition.Local] = addition;
                body.Add(Instruction(CilOperation.Add, new CilOperand.None()));
                index += addition.Length - 1;
                continue;
            }
            body.Add(statements[index]);
        }
    }

    private static bool EndsLoading(List<CilInstruction> body, int local) =>
        body.FindLast(static instruction => instruction.Operation != CilOperation.Nop) is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var loaded } } && loaded == local;

    // The addition the statements start with, just before the store of its local.
    private static Addition? ReadAddition(ReadOnlySpan<CilInstruction> statements) => statements switch
    {
        [{ Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: not 0 and var factor } },
        { Operation: CilOperation.MultiplyChecked },
        { Operation: CilOperation.AddChecked },
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }, ..] =>
            new Addition(local, 3, Checked: true, Widens: false, factor),
        [{ Operation: CilOperation.AddChecked },
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }, ..] =>
            new Addition(local, 1, Checked: true, Widens: false, Factor: 1),
        [{ Operation: CilOperation.ConvertInt64 },
        { Operation: CilOperation.Add },
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } }, ..] =>
            new Addition(local, 2, Checked: false, Widens: true, Factor: 1),
        _ => null,
    };

    private static ElementwiseNode SignFlipped(ElementwiseNode value, CliValueKind kind) => Combine(CilOperation.BitwiseXor, value,
        kind == CliValueKind.I4
            ? new Linear(0, int.MinValue)
            : new Invariant([Instruction(CilOperation.LoadInt64, new CilOperand.ConstantI8(long.MinValue))], CliValueKind.I8))!;

    private static CilInstruction Local(CilOperation operation) => Instruction(operation, new CilOperand.Index(ConditionLocal));

    // Length instructions add a value to Local.
    private sealed record Addition(int Local, int Length, bool Checked, bool Widens, int Factor);
}
