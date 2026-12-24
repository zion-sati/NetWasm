// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ValueFitProver(IDeclaredValueRanges declared) : IValueFitProver
{
    // How many bitwise operations deep a value's operands are followed back.
    private const int BitwiseDepth = 4;

    private readonly IDeclaredValueRanges _declared = declared ?? throw new ArgumentNullException(nameof(declared));

    public bool Fits(
        StackSlotProducers producers,
        CilMethodBody body,
        int consumer,
        int slot,
        NarrowIntegerType target,
        IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? known) =>
        Within(Pushed(producers, body, consumer, slot, 0, known), target) || Within(Known(known, body, consumer, slot), target);

    private static bool Within(IntegerRange? range, NarrowIntegerType target) => range is { } known && known.Within(target.Range);

    // The range the analysis found for the value in `slot` of the instruction's entry stack, if it reached it.
    private static IntegerRange? Known(IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? known, CilMethodBody body,
        int instruction, int slot) =>
        known is not null && known.TryGetValue(body.Instructions[instruction].Offset, out var stack) ? stack[slot] : null;

    // The range of the value in `slot` of the consumer's entry stack, where the instruction that pushed it in the
    // consumer's block bounds it, by its operation or its declared type; a bitwise operation's operands are taken from
    // the known ranges when pushed before its block. The finder asks the analysis for the entry stacks of these same
    // bitwise operations.
    private IntegerRange? Pushed(StackSlotProducers producers, CilMethodBody body, int consumer, int slot, int depth,
        IReadOnlyDictionary<int, ImmutableArray<IntegerRange?>>? known)
    {
        if (producers.Find(consumer, slot) is not int producer) return null;
        var instruction = body.Instructions[producer];
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32:
                var constant = ((CilOperand.ConstantI4)instruction.Operand).Value;
                return new(constant, constant);
            case CilOperation.ConvertNumeric:
                return NarrowIntegerType.Of((CilOperand.NumericConversion)instruction.Operand)?.Range;
            case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned:
                return new(0, 1);
            case CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor when depth < BitwiseDepth:
                // Of two values of 0 to 2^n - 1, the and is at most the lesser and the or or xor at most 2^n - 1.
                var operands = producers.Stacks[instruction.Offset].Length;
                if ((Pushed(producers, body, producer, operands - 2, depth + 1, known) ?? Known(known, body, producer, operands - 2))
                        is not { } left ||
                    (Pushed(producers, body, producer, operands - 1, depth + 1, known) ?? Known(known, body, producer, operands - 1))
                        is not { } right ||
                    left.Low < 0 || right.Low < 0)
                {
                    return null;
                }
                return instruction.Operation == CilOperation.BitwiseAnd
                    ? new(0, Int128.Min(left.High, right.High))
                    : new(0, (Int128.One << (int)(128 - Int128.LeadingZeroCount(Int128.Max(left.High, right.High)))) - 1);
            default:
                return _declared.Of(body, instruction);
        }
    }
}
