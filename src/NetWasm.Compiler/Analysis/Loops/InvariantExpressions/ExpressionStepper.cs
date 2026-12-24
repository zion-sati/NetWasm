// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal sealed class ExpressionStepper(ICalledMethodResolver calledMethods, IInvariantCallClassifier calls) : IExpressionStepper
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IInvariantCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    // Applies one instruction to the stack and the temporaries written on the
    // way to it; false for an instruction an expression cannot contain.
    public bool Apply(InvariantExpressionScope scope, int first, int index, ExpressionWalk walk)
    {
        var (body, targets, written) = (scope.Body, scope.Targets, scope.Written);
        var instructions = body.Instructions;
        var instruction = instructions[index];
        var state = walk.State;
        var stack = state.Stack;
        switch (instruction.Operation)
        {
            case CilOperation.Nop:
                return true;
            case CilOperation.LoadInt32:
                stack.Add(CliValueKind.I4);
                return true;
            case CilOperation.LoadInt64:
                stack.Add(CliValueKind.I8);
                return true;
            case CilOperation.LoadFloat32:
                stack.Add(CliValueKind.F4);
                return true;
            case CilOperation.LoadFloat64:
                stack.Add(CliValueKind.F8);
                return true;
            case CilOperation.LoadLocal when instruction.Operand is CilOperand.Index { Value: var local } &&
                (uint)local < (uint)body.Locals.Length && Scalar(body.Locals[local]):
                // A local the loop changes is read only as a temporary this run wrote.
                if (written.Contains((false, local)) && !state.Assigned.Contains(local)) return false;
                stack.Add(body.Locals[local]);
                return true;
            case CilOperation.LoadArgument when instruction.Operand is CilOperand.Index { Value: var argument }:
                if (written.Contains((true, argument)) || Argument(body, argument) is not { } kind) return false;
                stack.Add(kind);
                return true;
            case CilOperation.StoreLocal when instruction.Operand is CilOperand.Index { Value: var local } &&
                (uint)local < (uint)body.Locals.Length:
                if (stack.Count == 0) return false;
                stack.RemoveAt(stack.Count - 1);
                state.Assigned.Add(local);
                return true;
            case CilOperation.Duplicate:
                if (stack.Count == 0) return false;
                stack.Add(stack[^1]);
                return true;
            case CilOperation.Pop:
                return Pop(stack, 1);
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or
                CilOperation.BitwiseAnd or CilOperation.BitwiseOr or CilOperation.BitwiseXor:
                return Binary(stack, integerAllowed: true);
            case CilOperation.Divide or CilOperation.Remainder:
                // Only a floating division or remainder, which cannot throw.
                return Binary(stack, integerAllowed: false);
            case CilOperation.ShiftLeft or CilOperation.ShiftRightSigned or CilOperation.ShiftRightUnsigned:
                if (!Pop(stack, 1)) return false;
                return stack.Count > 0;
            case CilOperation.Negate or CilOperation.OnesComplement:
                return stack.Count > 0;
            case CilOperation.CompareEqual or CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned or
                CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned:
                if (!Pop(stack, 2)) return false;
                stack.Add(CliValueKind.I4);
                return true;
            case CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned:
                return Convert(stack, CliValueKind.I4);
            case CilOperation.ConvertInt64 or CilOperation.ConvertInt64Unsigned:
                return Convert(stack, CliValueKind.I8);
            case CilOperation.ConvertFloat32:
                return Convert(stack, CliValueKind.F4);
            case CilOperation.ConvertFloat64 or CilOperation.ConvertFloatUnsigned:
                return Convert(stack, CliValueKind.F8);
            case CilOperation.Branch:
                if (targets[index] <= index || !Arrive(walk.Pending, targets[index], state.Copy())) return false;
                walk.Reachable = false;
                walk.Branches++;
                return true;
            case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                return Pop(stack, 1) && Conditional(targets, index, walk);
            case CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or
                CilOperation.BranchIfGreaterThanSigned or CilOperation.BranchIfGreaterThanUnsigned or
                CilOperation.BranchIfGreaterThanOrEqualSigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
                CilOperation.BranchIfLessThanSigned or CilOperation.BranchIfLessThanUnsigned or
                CilOperation.BranchIfLessThanOrEqualSigned or CilOperation.BranchIfLessThanOrEqualUnsigned:
                return Pop(stack, 2) && Conditional(targets, index, walk);
            case CilOperation.Call when _calledMethods.Resolve(instruction) is { } method && _calls.IsInvariant(instructions, first, index, method):
                var arguments = method.ArgumentCount;
                if (!Pop(stack, arguments)) return false;
                if (method.Signature.ReturnType != CliValueKind.Void) stack.Add(method.Signature.ReturnType);
                return true;
            default:
                return false;
        }
    }

    // A branch inside the run lands ahead of it.
    private static bool Conditional(int[] targets, int index, ExpressionWalk walk)
    {
        if (targets[index] <= index || !Arrive(walk.Pending, targets[index], walk.State.Copy())) return false;
        walk.Branches++;
        return true;
    }

    private static bool Arrive(Dictionary<int, ExpressionState> pending, int target, ExpressionState state)
    {
        if (!pending.TryGetValue(target, out var earlier))
        {
            pending.Add(target, state);
            return true;
        }
        if (!earlier.Matches(state)) return false;
        pending[target] = earlier.Meet(state);
        return true;
    }

    private static bool Pop(List<CliValueKind> stack, int count)
    {
        if (stack.Count < count) return false;
        stack.RemoveRange(stack.Count - count, count);
        return true;
    }

    private static bool Binary(List<CliValueKind> stack, bool integerAllowed)
    {
        if (stack.Count < 2) return false;
        var right = stack[^1];
        var left = stack[^2];
        if (!integerAllowed && (left is not (CliValueKind.F4 or CliValueKind.F8) || right is not (CliValueKind.F4 or CliValueKind.F8)))
        {
            return false;
        }
        stack.RemoveAt(stack.Count - 1);
        stack[^1] = left == right ? left : left is CliValueKind.F4 or CliValueKind.F8 ? left : right;
        return true;
    }

    private static bool Convert(List<CliValueKind> stack, CliValueKind kind)
    {
        if (stack.Count == 0) return false;
        stack[^1] = kind;
        return true;
    }

    private static CliValueKind? Argument(CilMethodBody body, int argument)
    {
        if (!body.Method.IsStatic)
        {
            if (argument == 0) return null;
            argument--;
        }
        var parameters = body.Method.Signature.ParameterTypes;
        return (uint)argument < (uint)parameters.Length && Scalar(parameters[argument]) ? parameters[argument] : null;
    }

    // A value read by value: a reference or address would read memory the loop may change.
    private static bool Scalar(CliValueKind kind) =>
        kind is CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.V128;
}
