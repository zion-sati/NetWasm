// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal sealed class IdentityOperandReader : IIdentityOperandReader
{
    // The operand an operation leaves as it was, with what it says of a slot or of a comparison's operands: x | 0
    // is x, and x & c is x for x zero or one and c odd.
    public RangeValue? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack)
    {
        if (stack.Count < 2) return null;
        var (left, right) = (stack[^2], stack[^1]);
        return operation switch
        {
            CilOperation.BitwiseOr => right.Range == new IntegerRange(0, 0) ? left : left.Range == new IntegerRange(0, 0) ? right : null,
            CilOperation.BitwiseAnd => Odd(right) && Bit(left) ? left : Odd(left) && Bit(right) ? right : null,
            _ => null,
        };

        static bool Odd(RangeValue value) => value.Range is { } range && range.Low == range.High && (range.Low & 1) == 1;

        static bool Bit(RangeValue value) => value.Range is { } range && range.Low >= 0 && range.High <= 1;
    }
}
