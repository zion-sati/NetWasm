// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Conditions that only compute numbers have been merged into one branch: (!a | !b) leaves where either fails. This takes them
// apart again, into the comparisons that all hold in an iteration that matches. A comparison gives 0 or 1, so comparing that
// with zero turns it around or leaves it, an `or` of them is true when any holds and an `and` when all do.
//
// Where a comparison's instructions start is taken to be behind the comparison ahead of it. The body parser, which must find
// just the two operands there, refuses the loop where that is wrong. A branch that is no such list is read by the next reader.
internal sealed class MergedConditionReader(IComparisonTestReader tests, IGuardComparisonReader next) : IGuardComparisonReader
{
    private readonly IComparisonTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IGuardComparisonReader _next = next ?? throw new ArgumentNullException(nameof(next));

    public IReadOnlyList<GuardComparison> Read(CilInstruction[] body, int start, LoopGuard guard)
    {
        ArgumentNullException.ThrowIfNull(body);
        return Comparisons(body, start, guard) ?? _next.Read(body, start, guard);
    }

    private IReadOnlyList<GuardComparison>? Comparisons(CilInstruction[] body, int start, LoopGuard guard)
    {
        var branch = body[guard.Branch].Operation;
        if (branch is not (CilOperation.BranchIfTrue or CilOperation.BranchIfFalse)) return null;
        var conditions = new Stack<Condition>();
        var operands = start;
        for (var index = start; index < guard.Branch; index++)
        {
            var operation = body[index].Operation;
            if (operation == CilOperation.Nop && operands == index)
            {
                operands++;
            }
            else if (operation is CilOperation.BitwiseOr or CilOperation.BitwiseAnd && operands == index)
            {
                if (conditions.Count < 2 || Merged(conditions.Pop(), conditions.Pop(), all: operation == CilOperation.BitwiseAnd) is not { } merged) return null;
                conditions.Push(merged);
                operands = index + 1;
            }
            else if (Compares(operation))
            {
                if (operands == index - 1 && conditions.Count > 0 && body[operands].Operand is CilOperand.ConstantI4 { Value: 0 })
                {
                    if (operation is not (CilOperation.CompareEqual or CilOperation.CompareGreaterThanUnsigned)) return null;
                    if (operation == CilOperation.CompareEqual) conditions.Push(Negated(conditions.Pop()));
                }
                else
                {
                    conditions.Push(new(All: true, [new(index, operands, Negated: false)]));
                }
                operands = index + 1;
            }
        }
        if (operands != guard.Branch || conditions.Count != 1) return null;
        var matching = guard.Taken == (branch == CilOperation.BranchIfTrue) ? conditions.Pop() : Negated(conditions.Pop());
        return matching.All || matching.Terms.Count == 1
            ? [.. matching.Terms.Select(term => new GuardComparison(_tests.Read(body[term.Comparison].Operation, term.Negated)!.Value, term.Start, term.Comparison, AgainstZero: false))]
            : null;
    }

    // A branch in here is a span index check's.
    private static bool Compares(CilOperation operation) => operation is CilOperation.CompareEqual or
        CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or
        CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned;

    // One term is as much all of them as any of them.
    private static Condition? Merged(Condition second, Condition first, bool all) =>
        (first.All == all || first.Terms.Count == 1) && (second.All == all || second.Terms.Count == 1)
            ? new(all, [.. first.Terms, .. second.Terms])
            : null;

    private static Condition Negated(Condition condition) =>
        new(!condition.All, [.. condition.Terms.Select(static term => term with { Negated = !term.Negated })]);

    // True when all terms hold, or when any does.
    private sealed record Condition(bool All, IReadOnlyList<Term> Terms);

    // The comparison at an index of the body, whose operands' instructions begin at Start.
    private readonly record struct Term(int Comparison, int Start, bool Negated);
}
