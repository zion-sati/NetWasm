// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DefaultOrder;

// What each instruction a comparison runs makes of the values it reads, in one case of the order of the two compared
// values. Null where the result depends on more than the case: on the values themselves, or on an object the reading
// was not given. Every answer holds for every pair of values in the case, so three readings prove a comparison.
internal static class OrderValues
{
    // The compared values of an element type as they load: the stack kind, the relations that order them, and whether
    // they hold 16 bits or fewer. Null for any other type: only the integers and char sort through T's typed
    // comparisons with no pass of their own (float and double move NaNs first) and compare by their order alone
    // (bool's CompareTo tests a value against false).
    public static OrderOperand? Operand(CliTypeIdentity element, OrderSide side) => element.CanonicalName switch
    {
        "primitive:i1" or "primitive:i2" => new(side, CliValueKind.I4, OrderRelations.Signed, true),
        "primitive:u1" or "primitive:u2" or "primitive:char" =>
            new(side, CliValueKind.I4, OrderRelations.Signed | OrderRelations.Unsigned, true),
        "primitive:i4" => new(side, CliValueKind.I4, OrderRelations.Signed, false),
        "primitive:u4" => new(side, CliValueKind.I4, OrderRelations.Unsigned, false),
        "primitive:i8" => new(side, CliValueKind.I8, OrderRelations.Signed, false),
        "primitive:u8" => new(side, CliValueKind.I8, OrderRelations.Unsigned, false),
        "primitive:nativeint" => new(side, CliValueKind.NativeInt, OrderRelations.Signed, false),
        "primitive:nativeuint" => new(side, CliValueKind.NativeInt, OrderRelations.Unsigned, false),
        _ => null,
    };

    // Whether an indirect load of the type reads an element's value as it loads: the same type, or one of the same
    // size, which loads the same bits (ldind.i8 serves ulong and ldind.i4 uint); a narrower one must also extend as the
    // element does, so ldind.u2 serves char and ushort but not short.
    public static bool LoadsAsElement(CliTypeIdentity loaded, CliTypeIdentity element) =>
        loaded.CanonicalName == element.CanonicalName || (loaded.CanonicalName, element.CanonicalName) switch
        {
            ("primitive:u2", "primitive:char") => true,
            ("primitive:i4", "primitive:u4") or ("primitive:u4", "primitive:i4") => true,
            ("primitive:i8", "primitive:u8") or ("primitive:u8", "primitive:i8") => true,
            ("primitive:nativeint", "primitive:nativeuint") or ("primitive:nativeuint", "primitive:nativeint") => true,
            _ => false,
        };

    // Whether the two values are equal, or null when the case does not decide it.
    public static bool? AreEqual(OrderValue left, OrderValue right, OrderCase order) => (left, right) switch
    {
        (OrderConstant first, OrderConstant second) when first.Kind == second.Kind => first.Value == second.Value,
        (OrderOperand first, OrderOperand second) when Comparable(first, second) =>
            Relation(first.Side, second.Side, order) == OrderCase.Equal,
        (OrderSign, OrderConstant { Value: 0 }) or (OrderConstant { Value: 0 }, OrderSign) => false,
        (OrderNull, OrderNull) => true,
        _ => null,
    };

    // How the first value orders against the second under the signed or unsigned relation, or null when the case does
    // not decide it.
    public static OrderCase? Compare(OrderValue left, OrderValue right, bool unsigned, OrderCase order) => (left, right) switch
    {
        (OrderConstant first, OrderConstant second) when first.Kind == second.Kind =>
            Of(unsigned ? Unsigned(first).CompareTo(Unsigned(second)) : first.Value.CompareTo(second.Value)),
        (OrderOperand first, OrderOperand second) when Comparable(first, second) &&
            (first.Relations & (unsigned ? OrderRelations.Unsigned : OrderRelations.Signed)) != 0 =>
            Relation(first.Side, second.Side, order),
        // A nonzero value is above zero unsigned.
        (OrderSign sign, OrderConstant { Value: 0 }) => unsigned ? OrderCase.Greater : Of(sign.Sign),
        (OrderConstant { Value: 0 }, OrderSign sign) => unsigned ? OrderCase.Less : Of(-sign.Sign),
        _ => null,
    };

    // Whether a value tested by brtrue, brfalse or a select's condition is nonzero.
    public static bool? IsTrue(OrderValue value) => value switch
    {
        OrderConstant constant => constant.Value != 0,
        OrderSign => true,
        OrderNull => false,
        _ => null,
    };

    // A binary operation: any on two constants, and a subtraction of two bounded compared values, which is their
    // order's sign (zero when they are equal).
    public static OrderValue? Combine(CilOperation operation, OrderValue left, OrderValue right, OrderCase order) =>
        (operation, left, right) switch
        {
            (CilOperation.Subtract, OrderOperand first, OrderOperand second) when
                Comparable(first, second) && first.Bounded && first.Kind == CliValueKind.I4 =>
                Relation(first.Side, second.Side, order) switch
                {
                    OrderCase.Less => new OrderSign(-1),
                    OrderCase.Greater => new OrderSign(1),
                    _ => new OrderConstant(0, CliValueKind.I4),
                },
            (_, OrderConstant first, OrderConstant second) when first.Kind == second.Kind =>
                Arithmetic(operation, first.Value, second.Value) is { } value ? Constant(value, first.Kind) : null,
            _ => null,
        };

    // A unary operation: negation keeps a sign's magnitude far from the ends, so it flips the sign.
    public static OrderValue? Apply(CilOperation operation, OrderValue value) => (operation, value) switch
    {
        (CilOperation.Negate, OrderSign sign) => new OrderSign(-sign.Sign),
        (CilOperation.Negate, OrderConstant constant) => Constant(unchecked(-constant.Value), constant.Kind),
        (CilOperation.OnesComplement, OrderConstant constant) => Constant(~constant.Value, constant.Kind),
        _ => null,
    };

    // A conversion between int32 and int64. Widening a compared value keeps its order: sign extension keeps both
    // relations (an unsigned value's high half stays above its low half), zero extension makes an unsigned value
    // non-negative and leaves a signed one only equality. Narrowing a constant truncates it; a compared value or a
    // sign only narrows from int32 to int32.
    public static OrderValue? Convert(CilOperation operation, OrderValue value) => (operation, value) switch
    {
        // Both keep the low 32 bits, which the stack holds as an int32 either way.
        (CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned, OrderConstant constant) =>
            new OrderConstant(unchecked((int)constant.Value), CliValueKind.I4),
        (CilOperation.ConvertInt64, OrderConstant constant) => new OrderConstant(constant.Value, CliValueKind.I8),
        (CilOperation.ConvertInt64Unsigned, OrderConstant constant) => new OrderConstant(
            constant.Kind == CliValueKind.I4 ? unchecked((uint)constant.Value) : constant.Value, CliValueKind.I8),
        (CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned, OrderOperand { Kind: CliValueKind.I4 }) => value,
        (CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned, OrderSign) => value,
        (CilOperation.ConvertInt64, OrderOperand { Kind: CliValueKind.I4 } operand) => operand with { Kind = CliValueKind.I8 },
        (CilOperation.ConvertInt64Unsigned, OrderOperand { Kind: CliValueKind.I4 } operand) => operand with
        {
            Kind = CliValueKind.I8,
            Relations = (operand.Relations & OrderRelations.Unsigned) != 0
                ? OrderRelations.Signed | OrderRelations.Unsigned
                : OrderRelations.None,
        },
        (CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned, OrderOperand { Kind: CliValueKind.I8 }) => value,
        (CilOperation.ConvertInt64, OrderSign) => value,
        _ => null,
    };

    // A comparison's result in the case: negative, zero or positive as the first value is below, equal to or above
    // the second.
    public static bool Answers(OrderValue result, OrderCase order) => (result, order) switch
    {
        (OrderConstant { Kind: CliValueKind.I4 } constant, OrderCase.Less) => constant.Value < 0,
        (OrderConstant { Kind: CliValueKind.I4 } constant, OrderCase.Equal) => constant.Value == 0,
        (OrderConstant { Kind: CliValueKind.I4 } constant, OrderCase.Greater) => constant.Value > 0,
        (OrderSign sign, OrderCase.Less) => sign.Sign < 0,
        (OrderSign sign, OrderCase.Greater) => sign.Sign > 0,
        _ => false,
    };

    // What a primitive's CompareTo returns when its own value orders against the other value it is given as `relation`
    // says: the difference of the two for a type of 16 bits or fewer, as Byte's, SByte's, Int16's, UInt16's and Char's
    // CompareTo return it (known by its sign where they differ), and -1, 0 or 1 for a wider one.
    public static OrderValue CompareToResult(OrderOperand value, OrderCase relation) => relation switch
    {
        OrderCase.Equal => new OrderConstant(0, CliValueKind.I4),
        _ when value.Bounded => new OrderSign(relation == OrderCase.Less ? -1 : 1),
        OrderCase.Less => new OrderConstant(-1, CliValueKind.I4),
        _ => new OrderConstant(1, CliValueKind.I4),
    };

    // How the receiver's value orders against the argument's in the case.
    public static OrderCase Between(OrderSide receiver, OrderSide argument, OrderCase order) => Relation(receiver, argument, order);

    public static OrderConstant Constant(long value, CliValueKind kind) =>
        new(kind == CliValueKind.I4 ? unchecked((int)value) : value, kind);

    // Two compared values are ordered by the same relations only where they load and widen alike.
    private static bool Comparable(OrderOperand first, OrderOperand second) =>
        first.Kind == second.Kind && first.Relations == second.Relations && first.Bounded == second.Bounded;

    private static OrderCase Relation(OrderSide first, OrderSide second, OrderCase order) =>
        first == second ? OrderCase.Equal
        : first == OrderSide.First ? order
        : order switch
        {
            OrderCase.Less => OrderCase.Greater,
            OrderCase.Greater => OrderCase.Less,
            _ => OrderCase.Equal,
        };

    private static OrderCase Of(int comparison) =>
        comparison < 0 ? OrderCase.Less : comparison > 0 ? OrderCase.Greater : OrderCase.Equal;

    private static ulong Unsigned(OrderConstant constant) =>
        constant.Kind == CliValueKind.I4 ? unchecked((uint)constant.Value) : unchecked((ulong)constant.Value);

    private static long? Arithmetic(CilOperation operation, long left, long right) => operation switch
    {
        CilOperation.Add => unchecked(left + right),
        CilOperation.Subtract => unchecked(left - right),
        CilOperation.Multiply => unchecked(left * right),
        CilOperation.BitwiseAnd => left & right,
        CilOperation.BitwiseOr => left | right,
        CilOperation.BitwiseXor => left ^ right,
        _ => null,
    };
}
