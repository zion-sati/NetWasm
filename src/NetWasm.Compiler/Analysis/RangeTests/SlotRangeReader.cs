// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RangeTests;

// Reads an ordered comparison with the constant on either side, a branch on one, and what comparing its result with zero turns
// around, which is how CIL writes `x >= c` and `x <= c` as values. A comparison no value or every value passes is none of these.
internal sealed class SlotRangeReader(IIntegerConstantReader constants, IArgumentKindReader arguments) : ISlotRangeReader
{
    private readonly IIntegerConstantReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly IArgumentKindReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public SlotRange? Read(CilMethodBody body, int last)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var negated = false;
        if (instructions[last].Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse)
        {
            negated = instructions[last].Operation == CilOperation.BranchIfFalse;
            last--;
        }
        for (; last >= 2 && AgainstZero(instructions, last) is { } equal; last -= 2)
        {
            negated ^= equal;
        }
        return Comparison(body, last) is { } compared
            ? negated ? compared with { Values = compared.Others } : compared
            : null;
    }

    // Whether the instructions that end at last test a value for being zero (true) or for not being it (false): `0 ceq`, and the
    // `0 cgt.un` that merged conditions have. The latter on a slot is a comparison of its own.
    private static bool? AgainstZero(ImmutableArray<CilInstruction> instructions, int last) =>
        instructions[last - 1].Operand is not CilOperand.ConstantI4 { Value: 0 } ? null
        : instructions[last].Operation == CilOperation.CompareEqual ? true
        : instructions[last].Operation == CilOperation.CompareGreaterThanUnsigned &&
          instructions[last - 2].Operation is not (CilOperation.LoadLocal or CilOperation.LoadArgument) ? false
        : null;

    private SlotRange? Comparison(CilMethodBody body, int last)
    {
        if (last < 2 || Relation(body.Instructions[last].Operation) is not { } relation) return null;
        if (_constants.Read(body.Instructions, last - 1) is { First: > 0 } right)
        {
            return Range(body, right.First - 1, right, relation, right.First - 1);
        }
        return _constants.Read(body.Instructions, last - 2) is { } left ? Range(body, last - 1, left, Mirrored(relation), left.First) : null;
    }

    private static RangeComparison? Relation(CilOperation operation) => operation switch
    {
        CilOperation.CompareLessThanSigned => RangeComparison.Less,
        CilOperation.CompareLessThanUnsigned => RangeComparison.LessUnsigned,
        CilOperation.CompareGreaterThanSigned => RangeComparison.Greater,
        CilOperation.CompareGreaterThanUnsigned => RangeComparison.GreaterUnsigned,
        _ => RangeComparisons.Of(operation, taken: true),
    };

    // c < x is x > c.
    private static RangeComparison Mirrored(RangeComparison relation) => relation switch
    {
        RangeComparison.Less => RangeComparison.Greater,
        RangeComparison.LessOrEqual => RangeComparison.GreaterOrEqual,
        RangeComparison.Greater => RangeComparison.Less,
        RangeComparison.GreaterOrEqual => RangeComparison.LessOrEqual,
        RangeComparison.LessUnsigned => RangeComparison.GreaterUnsigned,
        RangeComparison.LessOrEqualUnsigned => RangeComparison.GreaterOrEqualUnsigned,
        RangeComparison.GreaterUnsigned => RangeComparison.LessUnsigned,
        RangeComparison.GreaterOrEqualUnsigned => RangeComparison.LessOrEqualUnsigned,
        _ => relation,
    };

    private SlotRange? Range(CilMethodBody body, int load, IntegerConstant constant, RangeComparison relation, int first)
    {
        if (SlotKind(body, body.Instructions[load]) != constant.Kind || IntegerRange.Of(constant.Kind) is not { } signed) return null;
        var domain = relation >= RangeComparison.LessUnsigned ? new IntegerRange(0, signed.High - signed.Low) : signed;
        var bound = constant.Value < domain.Low ? constant.Value + domain.High + 1 : constant.Value;
        IntegerRange? values = relation switch
        {
            RangeComparison.Less or RangeComparison.LessUnsigned => new(domain.Low, bound - 1),
            RangeComparison.LessOrEqual or RangeComparison.LessOrEqualUnsigned => new(domain.Low, bound),
            RangeComparison.Greater or RangeComparison.GreaterUnsigned => new(bound + 1, domain.High),
            RangeComparison.GreaterOrEqual or RangeComparison.GreaterOrEqualUnsigned => new(bound, domain.High),
            // An equality has no side.
            _ => null,
        };
        return values is { } passing && passing.Low <= passing.High && passing != domain
            ? new(body.Instructions[load], constant.Kind, domain, passing, first)
            : null;
    }

    private CliValueKind? SlotKind(CilMethodBody body, CilInstruction load) => load switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } => body.Locals[local],
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => _arguments.Read(body, argument),
        _ => null,
    };
}
