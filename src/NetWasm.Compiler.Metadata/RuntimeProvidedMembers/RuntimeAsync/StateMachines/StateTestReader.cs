// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal sealed class StateTestReader(IStateComparisonDecider comparisons, IKeptInstructionDecider kept) : IStateTestReader
{
    private readonly IKeptInstructionDecider _kept = kept ?? throw new ArgumentNullException(nameof(kept));
    private readonly IStateComparisonDecider _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public StateTest? Read(ImmutableArray<CilInstruction> instructions, int at, MoveNextRewrite rewrite, StateSet states, int start)
    {
        ArgumentNullException.ThrowIfNull(rewrite);
        var next = instructions[at];
        switch (next.Operation)
        {
            case CilOperation.Pop:
                return new(StateTestOutcome.Never, at + 1);
            // Equality with zero.
            case CilOperation.BranchIfFalse:
                return Compared(CilOperation.BranchIfEqual, next.Operand, 0, at + 1);
            case CilOperation.BranchIfTrue:
                return Compared(CilOperation.BranchIfNotEqual, next.Operand, 0, at + 1);
            case CilOperation.LoadInt32 when next.Operand is CilOperand.ConstantI4 { Value: var constant } && _kept.Keeps(rewrite, at + 1):
                var test = instructions[at + 1];
                // `ldc.i4 k; pop; pop`: a test the decoder emptied (a branch to the next instruction).
                return test.Operation == CilOperation.Pop && _kept.Keeps(rewrite, at + 2) && instructions[at + 2].Operation == CilOperation.Pop
                    ? new(StateTestOutcome.Never, at + 3)
                    : Compared(test.Operation, test.Operand, constant, at + 2);
            default:
                return null;
        }

        StateTest? Compared(CilOperation operation, CilOperand target, int constant, int end) =>
            _comparisons.Decide(operation, target, states, start, constant) is { } outcome ? new(outcome, end) : null;
    }
}
