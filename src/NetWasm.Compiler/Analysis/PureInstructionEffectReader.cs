// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Wasm masks a shift count, so a shift never traps; a conversion to an integer must start from one, since a
// floating-point value may not fit. An integer division or remainder traps only for a divisor of 0, or -1 when signed
// (MinValue / -1 overflows), so one whose divisor is a known constant other than those never traps (`x % 2 == 0`).
internal sealed class PureInstructionEffectReader(IArgumentKindReader arguments) : IPureInstructionEffectReader
{
    private readonly IArgumentKindReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public (int Pops, CliValueKind Result)? Read(
        CilMethodBody body,
        CilInstruction instruction,
        ImmutableArray<CliValueKind> entry,
        long? divisor)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instruction);
        // The entry stack holds what the instruction pops.
        CliValueKind Top(int depth) => entry[^(depth + 1)];
        bool Integer(int depth) => Top(depth) is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.NativeInt;
        (int, CliValueKind)? Numeric(int pops, CliValueKind result) =>
            Enumerable.Range(0, pops).All(depth => IsNumber(Top(depth))) && IsNumber(result)
                ? (pops, result)
                : null;
        (int, CliValueKind)? Binary() =>
            Top(0) == Top(1) ? Numeric(2, Top(0)) :
            (Top(0), Top(1)) is (CliValueKind.I4, CliValueKind.NativeInt) or (CliValueKind.NativeInt, CliValueKind.I4)
                ? Numeric(2, CliValueKind.NativeInt)
                : null;
        (int, CliValueKind)? Convert(CliValueKind result) =>
            Integer(0) || result is CliValueKind.F4 or CliValueKind.F8 ? Numeric(1, result) : null;
        return instruction.Operation switch
        {
            CilOperation.LoadLocal when instruction.Operand is CilOperand.Index { Value: var index } &&
                index < body.Locals.Length => Numeric(0, body.Locals[index]),
            CilOperation.LoadArgument when instruction.Operand is CilOperand.Index { Value: var index } &&
                _arguments.Read(body, index) is { } argument => Numeric(0, argument),
            CilOperation.LoadInt32 => (0, CliValueKind.I4),
            CilOperation.LoadInt64 => (0, CliValueKind.I8),
            CilOperation.LoadFloat32 => (0, CliValueKind.F4),
            CilOperation.LoadFloat64 => (0, CliValueKind.F8),
            CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply => Binary(),
            CilOperation.Divide or CilOperation.Remainder when Integer(0) && Integer(1) && divisor is { } value &&
                value is not (0 or -1) => Binary(),
            CilOperation.DivideUnsigned or CilOperation.RemainderUnsigned when Integer(0) && Integer(1) &&
                divisor is { } value && value != 0 => Binary(),
            CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor when Integer(0) && Integer(1) => Binary(),
            CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned when
                Integer(1) && Top(0) is CliValueKind.I4 or CliValueKind.NativeInt => Numeric(2, Top(1)),
            CilOperation.Negate => Numeric(1, Top(0)),
            CilOperation.OnesComplement when Integer(0) => Numeric(1, Top(0)),
            CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned when
                Binary() is not null => Numeric(2, CliValueKind.I4),
            CilOperation.Select when Top(0) == CliValueKind.I4 && Top(1) == Top(2) => Numeric(3, Top(1)),
            CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned => Convert(CliValueKind.I4),
            CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned => Convert(CliValueKind.I8),
            CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt => Convert(CliValueKind.NativeInt),
            CilOperation.ConvertFloat32 => Convert(CliValueKind.F4),
            CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned => Convert(CliValueKind.F8),
            CilOperation.ConvertNumeric when instruction.Operand is CilOperand.NumericConversion { Checked: false } conversion =>
                Convert(conversion.Native ? CliValueKind.NativeInt : conversion.BitWidth == 64 ? CliValueKind.I8 : CliValueKind.I4),
            _ => null,
        };
    }

    // The kinds a select chooses between: the numbers, never a reference or an address.
    private static bool IsNumber(CliValueKind kind) =>
        kind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt;
}
