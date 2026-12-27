// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Analysis.Loops.Elementwise.ElementwiseCil;

namespace NetWasm.Compiler.Analysis.Loops.Elementwise;

// What a node reads, folds and needs, and how two nodes combine.
internal static class ElementwiseNodes
{
    internal const int MaximumOffset = 1 << 16;

    internal static bool References(ElementwiseNode node) => node switch
    {
        Reference => true,
        Unary unary => References(unary.Operand),
        Binary binary => References(binary.Left) || References(binary.Right),
        Shift shift => References(shift.Value),
        _ => false,
    };

    internal static IEnumerable<Accumulator> Accumulators(ElementwiseNode node) => node switch
    {
        Accumulator accumulator => [accumulator],
        Unary unary => Accumulators(unary.Operand),
        Binary binary => Accumulators(binary.Left).Concat(Accumulators(binary.Right)),
        Shift shift => Accumulators(shift.Value),
        _ => [],
    };

    internal static ElementwiseNode? Combine(CilOperation operation, ElementwiseNode left, ElementwiseNode right)
    {
        if (left is Linear l && right is Linear r)
        {
            long scale, offset;
            switch (operation)
            {
                case CilOperation.Add:
                    (scale, offset) = ((long)l.Scale + r.Scale, (long)l.Offset + r.Offset);
                    break;
                case CilOperation.Subtract:
                    (scale, offset) = ((long)l.Scale - r.Scale, (long)l.Offset - r.Offset);
                    break;
                case CilOperation.Multiply when l.Scale == 0 || r.Scale == 0:
                    var (factor, term) = l.Scale == 0 ? (l.Offset, r) : (r.Offset, l);
                    (scale, offset) = ((long)term.Scale * factor, (long)term.Offset * factor);
                    break;
                case CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor when l.Scale == 0 && r.Scale == 0:
                    return new Linear(0, operation switch
                    {
                        CilOperation.BitwiseAnd => l.Offset & r.Offset,
                        CilOperation.BitwiseOr => l.Offset | r.Offset,
                        _ => l.Offset ^ r.Offset,
                    });
                default:
                    return operation == CilOperation.Divide ? null : new Binary(operation, left, right);
            }
            return Math.Abs(scale) < MaximumOffset && Math.Abs(offset) < MaximumOffset
                ? new Linear((int)scale, (int)offset)
                : new Binary(operation, left, right);
        }
        // An integer division can throw, so it stays in the loop's iterations.
        if (AsInvariant(left) is { } invariantLeft && AsInvariant(right) is { } invariantRight &&
            (operation != CilOperation.Divide || invariantLeft.Kind is CliValueKind.F4 or CliValueKind.F8))
        {
            return Hoisted(invariantLeft, [.. invariantRight.Code, Copy(new CilInstruction(0, 1, operation, new CilOperand.None()))],
                invariantRight.Kind);
        }
        // Vectors shift faster than they multiply.
        return operation != CilOperation.Multiply ? new Binary(operation, left, right)
            : PowerOfTwo(right) is { } count ? new Shift(CilOperation.ShiftLeft, left, count)
            : PowerOfTwo(left) is { } leftCount ? new Shift(CilOperation.ShiftLeft, right, leftCount)
            : new Binary(operation, left, right);
    }

    // The power of an integer constant that is one of two's: an int's, or a long's converted from it.
    internal static int? PowerOfTwo(ElementwiseNode node) => node switch
    {
        Linear { Scale: 0, Offset: > 0 and var value } when BitOperations.IsPow2(value) => BitOperations.Log2((uint)value),
        Invariant { Code: [{ Operand: CilOperand.ConstantI4 { Value: > 0 and var value } }, { Operation: CilOperation.ConvertInt64 }] }
            when BitOperations.IsPow2(value) => BitOperations.Log2((uint)value),
        _ => null,
    };

    internal static Invariant Hoisted(Invariant value, params CilInstruction[] code) =>
        new([.. value.Code, .. code], value.Kind);

    internal static Invariant Hoisted(Invariant value, ImmutableArray<CilInstruction> code, CliValueKind other) =>
        new([.. value.Code, .. code], value.Kind == CliValueKind.Unknown ? other : value.Kind);

    internal static Invariant? AsInvariant(ElementwiseNode node) => node switch
    {
        Invariant invariant => invariant,
        Linear { Scale: 0, Offset: var value } => new([Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(value))], CliValueKind.I4),
        _ => null,
    };

    // Every element a loop's body stores and reads, a store as the element it writes.
    internal static IEnumerable<Element> Accesses(ElementwiseLoop loop) =>
        loop.Stores.Select(static store => new Element(store.Array, store.Offset, store.Type, Span: store.Span))
            .Concat(loop.Stores.SelectMany(static store => Elements(store.Value)))
            .Concat(loop.Folds.SelectMany(static fold => Elements(fold.Value)))
            .Concat(loop.Copies.Values)
            .Concat(loop.Values.Values.SelectMany(static value => Elements(value)));

    internal static int Depth(List<Store> stores, List<Fold> folds) =>
        stores.Select(static store => Depth(store.Value))
            .Concat(folds.Select(static fold => Depth(fold.Value) + 1))
            .Max() + 8;

    internal static IEnumerable<Element> Elements(ElementwiseNode node) => node switch
    {
        Element element => [element],
        Unary unary => Elements(unary.Operand),
        Binary binary => Elements(binary.Left).Concat(Elements(binary.Right)),
        Shift shift => Elements(shift.Value),
        _ => [],
    };

    // How many nodes emitting the value emits.
    internal static int Size(ElementwiseNode node) => node switch
    {
        Unary unary => 1 + Size(unary.Operand),
        Binary binary => 1 + Size(binary.Left) + Size(binary.Right),
        Shift shift => 1 + Size(shift.Value),
        _ => 1,
    };

    internal static int Depth(ElementwiseNode node) => node switch
    {
        Unary unary => Depth(unary.Operand),
        Binary binary => Math.Max(Depth(binary.Left), Depth(binary.Right) + 1),
        Shift shift => Depth(shift.Value) + 1,
        _ => 4,
    };

    // The stack kind of a value. An argument or local of unknown kind takes its
    // operation's other operand's; IL's binary operations take operands of one
    // kind, and IElementwiseLaneSupportDecider checks every operand against the loop's.
    internal static CliValueKind Kind(ElementwiseNode node) => node switch
    {
        Linear => CliValueKind.I4,
        Invariant invariant => invariant.Kind,
        Element element => Lane(element.Type),
        Unary unary => Kind(unary.Operand),
        Binary binary => Kind(binary.Left) is var left and not CliValueKind.Unknown ? left : Kind(binary.Right),
        // The remaining node shifts a value.
        _ => Kind(((Shift)node).Value),
    };
}
