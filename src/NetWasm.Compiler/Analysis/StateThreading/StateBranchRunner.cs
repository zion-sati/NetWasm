// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A branch on the state goes one way. Any other conditional branch stays, and a `br` is where the block goes on to. A
// leave stays, and empties the stack.
internal sealed class StateBranchRunner(IStateOperationEvaluator operations, IStateNumberEraser erased) : IStateInstructionRunner
{
    private readonly IStateOperationEvaluator _operations = operations ?? throw new ArgumentNullException(nameof(operations));
    private readonly IStateNumberEraser _erased = erased ?? throw new ArgumentNullException(nameof(erased));

    public bool? Run(StateWalk walk, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operand is not CilOperand.BranchTarget { Offset: var target }) return null;
        switch (instruction.Operation)
        {
            case CilOperation.Branch:
                walk.Next = target;
                return true;
            case CilOperation.Leave:
                walk.Kept.Add(instruction);
                walk.Stack.Clear();
                walk.Taken = target;
                return true;
            case CilOperation.BranchIfTrue:
                return Test(walk, instruction, target, CilOperation.BranchIfNotEqual, new(0, FromState: false, Pushed: null), walk.Stack.Pop());
            case CilOperation.BranchIfFalse:
                return Test(walk, instruction, target, CilOperation.BranchIfEqual, new(0, FromState: false, Pushed: null), walk.Stack.Pop());
            default:
                return Test(walk, instruction, target, instruction.Operation, walk.Stack.Pop(), walk.Stack.Pop());
        }
    }

    private bool Test(StateWalk walk, CilInstruction branch, int target, CilOperation comparison, StateValue right, StateValue left)
    {
        StateValue[] operands = [left, right];
        if (left.Number is { } first && right.Number is { } second && operands.Any(static operand => operand.FromState))
        {
            foreach (var operand in operands) _erased.Erase(walk, operand);
            walk.Next = _operations.Evaluate(comparison, first, second) == 1 ? target : branch.NextOffset;
            walk.Decided = true;
            return true;
        }
        if (operands.Any(static operand => operand.OnlyKnown)) return false;
        walk.Kept.Add(branch);
        walk.Taken = target;
        walk.Next = branch.NextOffset;
        return true;
    }
}
