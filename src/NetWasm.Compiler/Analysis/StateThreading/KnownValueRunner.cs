// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// Constants, and copies and drops of known values, which need no dup and no pop.
internal sealed class KnownValueRunner(IStateNumberWriter numbers, IStateNumberEraser erased) : IStateInstructionRunner
{
    private readonly IStateNumberWriter _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly IStateNumberEraser _erased = erased ?? throw new ArgumentNullException(nameof(erased));

    public bool? Run(StateWalk walk, CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(instruction);
        switch (instruction)
        {
            case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } }:
                _numbers.Write(walk, instruction, constant, fromState: false);
                return true;
            case { Operation: CilOperation.Duplicate } when walk.Stack.Peek() is { Number: { } number, FromState: var fromState }:
                _numbers.Write(walk, instruction, number, fromState);
                return true;
            case { Operation: CilOperation.Pop } when walk.Stack.Peek().Number is not null:
                _erased.Erase(walk, walk.Stack.Pop());
                return true;
            default:
                return null;
        }
    }
}
