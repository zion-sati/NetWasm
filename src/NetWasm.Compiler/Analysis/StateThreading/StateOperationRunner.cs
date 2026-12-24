// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A comparison of the state with a constant, or arithmetic on the two, is a number the state settles. An operation on two
// constants is left to constant folding.
internal sealed class StateOperationRunner(IStateOperationEvaluator operations, IStateNumberWriter numbers, IStateNumberEraser erased)
    : IStateInstructionRunner
{
    private readonly IStateOperationEvaluator _operations = operations ?? throw new ArgumentNullException(nameof(operations));
    private readonly IStateNumberWriter _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly IStateNumberEraser _erased = erased ?? throw new ArgumentNullException(nameof(erased));

    public bool? Run(StateWalk walk, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(instruction);
        // Evaluating an operation tells whether it takes two int32s, before the walk is asked for them.
        if (instruction.Operand is CilOperand.BranchTarget || _operations.Evaluate(instruction.Operation, 0, 0) is null ||
            walk.Stack.ElementAt(1) is not { Number: { } left } first || walk.Stack.Peek() is not { Number: { } right } second ||
            !(first.FromState || second.FromState))
        {
            return null;
        }
        _erased.Erase(walk, walk.Stack.Pop());
        _erased.Erase(walk, walk.Stack.Pop());
        _numbers.Write(walk, instruction, _operations.Evaluate(instruction.Operation, left, right)!.Value, fromState: true);
        return true;
    }
}
