// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DefaultOrder;

// How the comparison's first value orders against its second, as T's default comparer orders them. A comparison is
// read once in each case (DefaultOrderClassifier).
internal enum OrderCase
{
    Less,
    Equal,
    Greater,
}

// The comparison's first value (x) or its second (y).
internal enum OrderSide
{
    First,
    Second,
}

// The relations that order a value as T's default comparer does, as the value sits on the stack: signed for the
// signed integers, unsigned for the unsigned ones, and both where every value is non-negative (byte, ushort and char,
// which load zero-extended). Equality needs neither: every conversion followed keeps two values apart.
[Flags]
internal enum OrderRelations
{
    None = 0,
    Signed = 1,
    Unsigned = 2,
}

// A value the reading knows: an integer constant, one of the two compared values, its address or its box, a nonzero
// integer known only by its sign, null, or a value it must not use (a receiver or target it was not given).
internal abstract record OrderValue;

// An int32 constant is held sign-extended; Kind is I4 or I8.
internal sealed record OrderConstant(long Value, CliValueKind Kind) : OrderValue;

// One of the compared values, as loaded or widened: Kind is its stack kind, Relations the relations that order it, and
// Bounded whether it holds 16 bits or fewer, so two such values subtract without overflow.
internal sealed record OrderOperand(OrderSide Side, CliValueKind Kind, OrderRelations Relations, bool Bounded) : OrderValue;

// The address of one of the compared values, as `ldarga` of its argument, `ldloca` of a local holding it, or a
// primitive's own this gives it.
internal sealed record OrderOperandAddress(OrderSide Side) : OrderValue;

// One of the compared values boxed as the element type, as an enum's `x.CompareTo(y)` passes y.
internal sealed record OrderBoxedOperand(OrderSide Side) : OrderValue;

// A difference of two bounded values that are not equal: negative or positive (Sign), never zero, and far from the
// int32 range's ends, so negating it keeps its sign.
internal sealed record OrderSign(int Sign) : OrderValue;

internal sealed record OrderNull : OrderValue;

internal sealed record OrderUnknown : OrderValue;
