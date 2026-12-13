// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.DefaultOrder;

internal interface IDefaultOrderClassifier
{
    // Whether the method, given two values of the element type as its arguments `first` and `first + 1`, orders every
    // two such values as the element type's default comparer does, by the sign of the int32 it returns, and does
    // nothing else: no effect, no exception, no other argument read.
    bool OrdersAsDefault(MethodInstanceModel comparison, int first, CliTypeIdentity element);
}

// Reads the comparison once for each way the two values can order (OrderCase): every instruction it runs must decide
// its result from the case alone (OrderValues), so the reading holds for every pair of values in the case, and the
// result must be negative, zero or positive as the case is. Calls are followed into their callees' specialized bodies,
// so `x.CompareTo(y)` and `Comparer<T>.Default.Compare(x, y)` read as the CoreLib methods they reach, and the
// subtraction byte, char, short and ushort compare by counts as their difference's sign. An enum orders as its
// underlying type, and its `x.CompareTo(y)` (Enum.CompareTo on x's address with y boxed, as the constrained call reaches
// it) answers as the underlying type's CompareTo. Anything else declines: a load or store of memory other than a
// compared value, a virtual call, a loop, an exception region, an allocation, or more instructions than a comparison
// needs.
internal sealed class DefaultOrderClassifier(
    ICalleeMethodBodyReader bodies,
    ICalledMethodResolver calledMethods,
    IRuntimeIntrinsicRegistry intrinsics,
    ITypeDefinitionResolver definitions,
    IMethodSpecializer specializer) : IDefaultOrderClassifier
{
    // Far more than any comparison of two integers runs, followed calls included.
    private const int StepLimit = 4096;

    private readonly ICalleeMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly ITypeDefinitionResolver _definitions = definitions ?? throw new ArgumentNullException(nameof(definitions));
    private readonly IMethodSpecializer _specializer = specializer ?? throw new ArgumentNullException(nameof(specializer));
    private readonly ConcurrentDictionary<string, CilMethodBody?> _specialized = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Method, int First, string Element), bool> _answers = new();

    public bool OrdersAsDefault(MethodInstanceModel comparison, int first, CliTypeIdentity element)
    {
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(element);
        return _answers.GetOrAdd((comparison.CanonicalName, first, element.CanonicalName), _ =>
        {
            var values = new OrderElement(element, Ordered(element));
            return OrderValues.Operand(values.Ordered, OrderSide.First) is not null &&
                Takes(comparison, first, element) &&
                Enum.GetValues<OrderCase>().All(order =>
                    Read(comparison, first, values, order) is { } result && OrderValues.Answers(result, order));
        });
    }

    // An enum orders as its underlying type; any other element as itself.
    private CliTypeIdentity Ordered(CliTypeIdentity element) =>
        element is { IsValueType: true, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
        _definitions.ResolveTypeIdentity(element) is { IsEnum: true, EnumUnderlyingType: var underlying }
            ? underlying
            : element;

    // An int32 result, and the two values as its arguments `first` and `first + 1`.
    private static bool Takes(MethodInstanceModel comparison, int first, CliTypeIdentity element)
    {
        var parameters = comparison.Signature.ParameterSignatureTypes;
        var index = first - (comparison.Definition.IsStatic ? 0 : 1);
        return comparison.Signature.ReturnType == CliValueKind.I4 &&
            index >= 0 && index + 1 < parameters.Length &&
            parameters[index].CanonicalName == element.CanonicalName &&
            parameters[index + 1].CanonicalName == element.CanonicalName;
    }

    // The comparison's result in the case, or null where the reading declines.
    private OrderValue? Read(MethodInstanceModel comparison, int first, OrderElement element, OrderCase order)
    {
        var arguments = new OrderValue[ArgumentCount(comparison)];
        Array.Fill<OrderValue>(arguments, new OrderUnknown());
        arguments[first] = OrderValues.Operand(element.Ordered, OrderSide.First)!;
        arguments[first + 1] = OrderValues.Operand(element.Ordered, OrderSide.Second)!;
        var active = new HashSet<string>(StringComparer.Ordinal);
        if (Frame(comparison, arguments, active) is not { } entry)
        {
            return null;
        }
        var frames = new Stack<OrderFrame>([entry]);
        for (var step = 0; step < StepLimit; step++)
        {
            var frame = frames.Peek();
            if (!frame.Visited.Add(frame.Offset) || !frame.Instructions.TryGetValue(frame.Offset, out var instruction))
            {
                return null;
            }
            frame.Offset = instruction.NextOffset;
            switch (Step(frame, instruction, element, order))
            {
                case StepOutcome.Next:
                    break;
                case StepOutcome.Call when _calledMethods.Resolve(instruction) is { } target &&
                    frame.Values.Count >= ArgumentCount(target):
                    var count = ArgumentCount(target);
                    var passed = frame.Values.GetRange(frame.Values.Count - count, count).ToArray();
                    frame.Values.RemoveRange(frame.Values.Count - count, count);
                    var constrained = frame.Constrained;
                    frame.Constrained = false;
                    if (constrained || IsEnumCompareTo(target))
                    {
                        // Only an enum's CompareTo follows the prefix, on the address of one value and a box of the other.
                        if (!constrained || !IsEnumCompareTo(target) ||
                            passed is not [OrderOperandAddress receiver, OrderBoxedOperand argument] ||
                            receiver.Side == argument.Side)
                        {
                            return null;
                        }
                        frame.Values.Add(OrderValues.CompareToResult(OrderValues.Operand(element.Ordered, receiver.Side)!,
                            OrderValues.Between(receiver.Side, argument.Side, order)));
                        break;
                    }
                    if (Frame(target, passed, active) is not { } callee)
                    {
                        return null;
                    }
                    frames.Push(callee);
                    break;
                case StepOutcome.Return when ReturnOf(frame) is { } returned:
                    frames.Pop();
                    active.Remove(frame.Method.CanonicalName);
                    if (frames.Count == 0)
                    {
                        return returned.Value;
                    }
                    if (returned.Value is { } value)
                    {
                        frames.Peek().Values.Add(value);
                    }
                    break;
                default:
                    return null;
            }
        }
        return null;
    }

    private bool IsEnumCompareTo(MethodInstanceModel method) =>
        _intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) && intrinsic == RuntimeIntrinsic.EnumCompareTo;

    // What one instruction does to the frame, or that it calls, returns or declines.
    private static StepOutcome Step(OrderFrame frame, CilInstruction instruction, OrderElement element, OrderCase order)
    {
        var values = frame.Values;
        switch (instruction)
        {
            case { Operation: CilOperation.Nop }:
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var index } }
                when (uint)index < (uint)frame.Arguments.Length:
                values.Add(frame.Arguments[index]);
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index { Value: var index } }
                when (uint)index < (uint)frame.Arguments.Length && frame.Arguments[index] is OrderOperand operand:
                values.Add(new OrderOperandAddress(operand.Side));
                return StepOutcome.Next;
            // A store to a local whose address was taken would change what the address reads.
            case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var index } }
                when values.Count > 0 && !frame.AddressedLocals.Contains(index):
                frame.Locals[index] = Pop(values);
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var index } }
                when frame.Locals.TryGetValue(index, out var local) && local is OrderOperand operand:
                frame.AddressedLocals.Add(index);
                values.Add(new OrderOperandAddress(operand.Side));
                return StepOutcome.Next;
            case { Operation: CilOperation.Box, Operand: CilOperand.TypeIdentity { Value: var type } }
                when values.Count > 0 && values[^1] is OrderOperand operand && type.CanonicalName == element.Type.CanonicalName:
                values[^1] = new OrderBoxedOperand(operand.Side);
                return StepOutcome.Next;
            case { Operation: CilOperation.Constrained, Operand: CilOperand.TypeIdentity { Value: var type } }
                when type.CanonicalName == element.Type.CanonicalName:
                frame.Constrained = true;
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var index } }
                when frame.Locals.TryGetValue(index, out var local):
                values.Add(local);
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } }:
                values.Add(new OrderConstant(constant, CliValueKind.I4));
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 { Value: var constant } }:
                values.Add(new OrderConstant(constant, CliValueKind.I8));
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadNull }:
                values.Add(new OrderNull());
                return StepOutcome.Next;
            case { Operation: CilOperation.Duplicate } when values.Count > 0:
                values.Add(values[^1]);
                return StepOutcome.Next;
            case { Operation: CilOperation.Pop } when values.Count > 0:
                Pop(values);
                return StepOutcome.Next;
            // A primitive's value through its address: Int32.CompareTo reads its m_value through this.
            case { Operation: CilOperation.LoadField, Operand: CilOperand.FieldInstance { Value: var field } }
                when values.Count > 0 && values[^1] is OrderOperandAddress address && !field.Definition.IsStatic &&
                    OrderValues.LoadsAsElement(field.FieldType, element.Ordered):
                values[^1] = OrderValues.Operand(element.Ordered, address.Side)!;
                return StepOutcome.Next;
            case { Operation: CilOperation.LoadObject, Operand: CilOperand.TypeIdentity { Value: var type } }
                when values.Count > 0 && values[^1] is OrderOperandAddress address &&
                    (type.CanonicalName == element.Type.CanonicalName || OrderValues.LoadsAsElement(type, element.Ordered)):
                values[^1] = OrderValues.Operand(element.Ordered, address.Side)!;
                return StepOutcome.Next;
            case { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var target } }:
                frame.Offset = target;
                return StepOutcome.Next;
            case { Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget branch }
                when values.Count > 0 && OrderValues.IsTrue(values[^1]) is { } truth:
                Pop(values);
                if (truth == (instruction.Operation == CilOperation.BranchIfTrue))
                {
                    frame.Offset = branch.Offset;
                }
                return StepOutcome.Next;
            case { Operand: CilOperand.BranchTarget branch } when values.Count > 1 &&
                Decide(instruction.Operation, values[^2], values[^1], order) is { } taken:
                values.RemoveRange(values.Count - 2, 2);
                if (taken)
                {
                    frame.Offset = branch.Offset;
                }
                return StepOutcome.Next;
            case
            {
                Operation: CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or
                    CilOperation.CompareGreaterThanUnsigned or CilOperation.CompareLessThanSigned or
                    CilOperation.CompareLessThanUnsigned
            }
                when values.Count > 1 && Decide(instruction.Operation, values[^2], values[^1], order) is { } holds:
                values.RemoveRange(values.Count - 2, 2);
                values.Add(new OrderConstant(holds ? 1 : 0, CliValueKind.I4));
                return StepOutcome.Next;
            case { Operation: CilOperation.Select } when values.Count > 2 && OrderValues.IsTrue(values[^1]) is { } selected:
                var chosen = selected ? values[^3] : values[^2];
                values.RemoveRange(values.Count - 3, 3);
                values.Add(chosen);
                return StepOutcome.Next;
            case { Operation: CilOperation.Negate or CilOperation.OnesComplement }
                when values.Count > 0 && OrderValues.Apply(instruction.Operation, values[^1]) is { } applied:
                values[^1] = applied;
                return StepOutcome.Next;
            case
            {
                Operation: CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
                    CilOperation.ConvertInt64Unsigned
            }
                when values.Count > 0 && OrderValues.Convert(instruction.Operation, values[^1]) is { } converted:
                values[^1] = converted;
                return StepOutcome.Next;
            case
            {
                Operation: CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.BitwiseAnd or
                    CilOperation.BitwiseOr or CilOperation.BitwiseXor
            }
                when values.Count > 1 && OrderValues.Combine(instruction.Operation, values[^2], values[^1], order) is { } combined:
                values.RemoveRange(values.Count - 2, 2);
                values.Add(combined);
                return StepOutcome.Next;
            case { Operation: CilOperation.Call }:
                return StepOutcome.Call;
            case { Operation: CilOperation.Return }:
                return StepOutcome.Return;
            default:
                return StepOutcome.Decline;
        }
    }

    // Whether a comparison holds, or a two-value branch is taken, in the case; null where the case does not decide it.
    private static bool? Decide(CilOperation operation, OrderValue left, OrderValue right, OrderCase order) => operation switch
    {
        CilOperation.CompareEqual or CilOperation.BranchIfEqual => OrderValues.AreEqual(left, right, order),
        CilOperation.BranchIfNotEqual => !OrderValues.AreEqual(left, right, order),
        CilOperation.CompareGreaterThanSigned or CilOperation.BranchIfGreaterThanSigned =>
            OrderValues.Compare(left, right, false, order) is { } relation ? relation == OrderCase.Greater : null,
        CilOperation.CompareGreaterThanUnsigned or CilOperation.BranchIfGreaterThanUnsigned =>
            OrderValues.Compare(left, right, true, order) is { } relation ? relation == OrderCase.Greater : null,
        CilOperation.CompareLessThanSigned or CilOperation.BranchIfLessThanSigned =>
            OrderValues.Compare(left, right, false, order) is { } relation ? relation == OrderCase.Less : null,
        CilOperation.CompareLessThanUnsigned or CilOperation.BranchIfLessThanUnsigned =>
            OrderValues.Compare(left, right, true, order) is { } relation ? relation == OrderCase.Less : null,
        CilOperation.BranchIfGreaterThanOrEqualSigned =>
            OrderValues.Compare(left, right, false, order) is { } relation ? relation != OrderCase.Less : null,
        CilOperation.BranchIfGreaterThanOrEqualUnsigned =>
            OrderValues.Compare(left, right, true, order) is { } relation ? relation != OrderCase.Less : null,
        CilOperation.BranchIfLessThanOrEqualSigned =>
            OrderValues.Compare(left, right, false, order) is { } relation ? relation != OrderCase.Greater : null,
        CilOperation.BranchIfLessThanOrEqualUnsigned =>
            OrderValues.Compare(left, right, true, order) is { } relation ? relation != OrderCase.Greater : null,
        _ => null,
    };

    // A frame for a call of the method with the values given: a method with its own IL that the compiler compiles as
    // written, not already being read (no recursion), whose specialized body has no exception region. A virtual method
    // counts: `call` runs the method it names, and the comparison read first is the implementation dispatch reaches.
    private OrderFrame? Frame(MethodInstanceModel method, OrderValue[] arguments, HashSet<string> active)
    {
        var definition = method.Definition;
        if (!definition.HasManagedBody || definition.IsRuntimeAsync ||
            definition.JSImport is not null || definition.WitImport is not null || definition.NativeImport is not null ||
            _intrinsics.TryGetIntrinsic(definition.Key, out _) ||
            method.DeclaringType.ContainsGenericParameters || method.MethodArguments.Any(static type => type.ContainsGenericParameters) ||
            !active.Add(method.CanonicalName))
        {
            return null;
        }
        var body = _specialized.GetOrAdd(method.CanonicalName, _ =>
            _bodies.TryReadMethodBody(method, out var read) ? _specializer.Rewrite(read) : null);
        if (body is null || !body.ExceptionRegions.IsEmpty || body.Instructions.IsEmpty)
        {
            active.Remove(method.CanonicalName);
            return null;
        }
        return new(method, body, arguments);
    }

    // What a ret returns: one value for a method with a result, none (a null Value) for a void one; null where the stack
    // holds other.
    private static Returned? ReturnOf(OrderFrame frame) =>
        frame.Method.Signature.ReturnType == CliValueKind.Void
            ? frame.Values.Count == 0 ? new Returned(null) : null
            : frame.Values.Count == 1 ? new Returned(frame.Values[0]) : null;

    private static int ArgumentCount(MethodInstanceModel method) =>
        method.Signature.ParameterTypes.Length + (method.Definition.IsStatic ? 0 : 1);

    private static OrderValue Pop(List<OrderValue> values)
    {
        var value = values[^1];
        values.RemoveAt(values.Count - 1);
        return value;
    }

    private sealed record Returned(OrderValue? Value);

    // The element type, and the type whose values order it: an enum's underlying type, else the element itself.
    private sealed record OrderElement(CliTypeIdentity Type, CliTypeIdentity Ordered);

    private enum StepOutcome
    {
        Next,
        Call,
        Return,
        Decline,
    }

    private sealed class OrderFrame(MethodInstanceModel method, CilMethodBody body, OrderValue[] arguments)
    {
        public MethodInstanceModel Method { get; } = method;
        public OrderValue[] Arguments { get; } = arguments;
        public Dictionary<int, CilInstruction> Instructions { get; } = body.Instructions.ToDictionary(instruction => instruction.Offset);
        public HashSet<int> Visited { get; } = [];
        public Dictionary<int, OrderValue> Locals { get; } = [];
        public HashSet<int> AddressedLocals { get; } = [];
        // Whether a constrained. prefix of the element type waits for its call.
        public bool Constrained { get; set; }
        public List<OrderValue> Values { get; } = [];
        public int Offset { get; set; } = body.Instructions[0].Offset;
    }
}
