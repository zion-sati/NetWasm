// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.FinalValues;

// The iteration is run on linear forms in place of numbers. Only locals and arguments declared int or uint take part, as
// a narrower one truncates what it is given. A checked add, a division, a call or a memory access is no linear sum, so a
// loop with an effect, or a check that could fail, has no iteration here.
//
// Cost: one walk of the loop's instructions, each on forms of at most MaximumTerms terms.
internal sealed class LoopIterationReader(ISlotAccessReader slots, ISlotDeclaredTypeReader declaredTypes) : ILoopIterationReader
{
    // The most locals and arguments one value may depend on.
    internal const int MaximumTerms = 8;

    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly ISlotDeclaredTypeReader _declaredTypes = declaredTypes ?? throw new ArgumentNullException(nameof(declaredTypes));

    public LoopIteration? Read(LoopMethod method, NaturalLoop loop)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(loop);
        if (Path(method, loop) is not { Count: > 0 } path || !TestsOnly(method, loop.Header)) return null;
        var stored = new Dictionary<Slot, LinearForm>();
        var stack = new Stack<LinearForm>();
        foreach (var index in path.SelectMany(method.Indices))
        {
            if (!Run(method.Body, method.Body.Instructions[index], stored, stack)) return null;
        }
        return new(stored);
    }

    // The loop's blocks after its header, in the order an iteration runs them; none when a block other than the header
    // has a choice of successors, or the header does not choose between the loop and the way out.
    private static List<int> Path(LoopMethod method, NaturalLoop loop)
    {
        var path = new List<int>();
        var successors = method.Graph.Successors;
        if (successors[loop.Header].Length != 2) return path;
        var inside = successors[loop.Header].Where(loop.Blocks.Contains).ToList();
        if (inside is not [var block]) return path;
        while (block != loop.Header)
        {
            path.Add(block);
            if (successors[block] is not [var next]) return [];
            block = next;
        }
        return path;
    }

    // Whether the header only compares ints it loads, so nothing but the loop needs it to run.
    private bool TestsOnly(LoopMethod method, int header) =>
        method.Indices(header).SkipLast(1).Select(index => method.Body.Instructions[index]).All(instruction =>
            _slots.Read(instruction) is { } access
                ? access.Kind == SlotAccessKind.Load && IsInt(method.Body, access.Slot)
                : instruction.Operation is CilOperation.Nop or CilOperation.LoadInt32 or CilOperation.CompareEqual or
                    CilOperation.CompareLessThanSigned or CilOperation.CompareLessThanUnsigned or
                    CilOperation.CompareGreaterThanSigned or CilOperation.CompareGreaterThanUnsigned);

    private bool IsInt(CilMethodBody body, Slot slot) =>
        _declaredTypes.Read(body, slot)?.CanonicalName is "primitive:i4" or "primitive:u4";

    private bool Run(CilMethodBody body, CilInstruction instruction, Dictionary<Slot, LinearForm> stored, Stack<LinearForm> stack)
    {
        if (_slots.Read(instruction) is { } access)
        {
            if (access.Kind == SlotAccessKind.Address || !IsInt(body, access.Slot)) return false;
            if (access.Kind == SlotAccessKind.Store) stored[access.Slot] = stack.Pop();
            else stack.Push(stored.GetValueOrDefault(access.Slot) ?? LinearForm.Of(access.Slot));
            return true;
        }
        switch (instruction.Operation)
        {
            case CilOperation.Nop or CilOperation.Branch:
                return true;
            case CilOperation.LoadInt32:
                stack.Push(LinearForm.Of(((CilOperand.ConstantI4)instruction.Operand).Value));
                return true;
            case CilOperation.Duplicate:
                stack.Push(stack.Peek());
                return true;
            case CilOperation.Pop:
                stack.Pop();
                return true;
            case CilOperation.Negate:
                stack.Push(stack.Pop().Times(-1));
                return true;
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or CilOperation.ShiftLeft:
                var right = stack.Pop();
                if (Combined(instruction.Operation, stack.Pop(), right) is not { } value || value.Coefficients.Count > MaximumTerms)
                {
                    return false;
                }
                stack.Push(value);
                return true;
            default:
                return false;
        }
    }

    // The sum, difference or product, when it is linear: a product with a constant factor, or a shift by a constant,
    // whose count IL leaves open outside 0 to 31.
    private static LinearForm? Combined(CilOperation operation, LinearForm left, LinearForm right) => operation switch
    {
        CilOperation.Add => left.Plus(right),
        CilOperation.Subtract => left.Plus(right.Times(-1)),
        CilOperation.Multiply when right.Coefficients.IsEmpty => left.Times(right.Constant),
        CilOperation.Multiply when left.Coefficients.IsEmpty => right.Times(left.Constant),
        CilOperation.ShiftLeft when right is { Coefficients.IsEmpty: true, Constant: >= 0 and < 32 } =>
            left.Times(1 << right.Constant),
        _ => null,
    };
}
