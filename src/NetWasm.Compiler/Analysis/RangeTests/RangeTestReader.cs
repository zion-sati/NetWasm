// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RangeTests;

// Two comparisons of one slot with constants: joined by an `and` or an `or`, or by the select that `c >= a && c <= b` becomes
// where it is a value, one of whose two values is then 0 or 1 and the other a comparison; or each with a branch of its own,
// side by side.
//
// They test a range when one of them bounds the slot from below and the other from above: two bounds on the same side leave
// one of them without a use, and one value or none in between is an equality or a constant.
internal sealed class RangeTestReader(ISlotRangeReader comparisons) : IRangeTestReader
{
    private readonly ISlotRangeReader _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public RangeTest? Read(CilMethodBody body, int last)
    {
        ArgumentNullException.ThrowIfNull(body);
        var end = body.Instructions[last];
        if (end.Operand is CilOperand.BranchTarget target) return Branched(body, target, last);
        if (end.Operation is not (CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.Select) ||
            _comparisons.Read(body, last - 1) is not { } second)
        {
            return null;
        }
        if (end.Operation == CilOperation.Select) return Selected(body, second, last);
        return Before(body, second) is { } first
            ? Joined(first, second, first.First, last, both: end.Operation == CilOperation.BitwiseAnd)
            : null;
    }

    private SlotRange? Before(CilMethodBody body, SlotRange comparison) =>
        comparison.First > 0 ? _comparisons.Read(body, comparison.First - 1) : null;

    // Two branches to one place go there when either comparison holds. A first one that goes just past the second leaves the
    // second to be taken when the first does not hold and the second does.
    private RangeTest? Branched(CilMethodBody body, CilOperand.BranchTarget target, int last)
    {
        if (_comparisons.Read(body, last) is not { } second || Before(body, second) is not { } first ||
            body.Instructions[second.First - 1].Operand is not CilOperand.BranchTarget other)
        {
            return null;
        }
        return other == target ? Joined(first, second, first.First, last, both: false)
            : other.Offset == body.Instructions[last].NextOffset ? Joined(Negated(first), second, first.First, last, both: true)
            : null;
    }

    // whenTrue, whenFalse, condition, select.
    private RangeTest? Selected(CilMethodBody body, SlotRange condition, int last)
    {
        var whenFalse = condition.First - 1;
        if (Truth(body, whenFalse) is { } otherwise)
        {
            // c ? x : 0 is c & x, and c ? x : 1 is !c | x.
            return _comparisons.Read(body, whenFalse - 1) is { } taken
                ? Joined(taken, otherwise ? Negated(condition) : condition, taken.First, last, both: !otherwise)
                : null;
        }
        // c ? 0 : x is !c & x, and c ? 1 : x is c | x.
        return _comparisons.Read(body, whenFalse) is { } other && Truth(body, other.First - 1) is { } chosen
            ? Joined(other, chosen ? condition : Negated(condition), other.First - 1, last, both: !chosen)
            : null;
    }

    private static SlotRange Negated(SlotRange comparison) => comparison with { Values = comparison.Others };

    private static bool? Truth(CilMethodBody body, int index) =>
        index >= 0 && body.Instructions[index].Operand is CilOperand.ConstantI4 { Value: var value and (0 or 1) } ? value == 1 : null;

    // Either comparison is true where not both of their opposites are.
    private static RangeTest? Joined(SlotRange first, SlotRange second, int start, int last, bool both)
    {
        if (first.Load.Operation != second.Load.Operation || first.Load.Operand != second.Load.Operand || first.Domain != second.Domain) return null;
        var range = both ? first.Values.Intersect(second.Values) : first.Others.Intersect(second.Others);
        return range is { } inside && inside.Low < inside.High && inside.Low > first.Domain.Low && inside.High < first.Domain.High
            ? new(start, last, first.Load, first.Kind, inside, Inside: both)
            : null;
    }
}
