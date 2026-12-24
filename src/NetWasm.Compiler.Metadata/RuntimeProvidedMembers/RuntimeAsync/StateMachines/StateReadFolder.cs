// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// The test may follow an `ldc.i4 k; sub` that starts a dispatch's states at k (`ldloc state; ldc.i4.1; sub; ldc.i4.1;
// ble.un` for states 1 and 2). A state machine's kickoff rewrite has the one state -1; an async iterator's has the
// states before the start, running, done and after each yield, its awaits no longer suspending the machine.
// Cost: a membership or bound lookup in `states` per read, and a switch's or chain's own cases.
internal sealed class StateReadFolder(
    IStateTestReader tests,
    IStateSwitchChainFolder chains,
    IInstructionDropper dropper,
    IKeptInstructionDecider kept) : IStateReadFolder
{
    private readonly IInstructionDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));
    private readonly IKeptInstructionDecider _kept = kept ?? throw new ArgumentNullException(nameof(kept));
    private readonly IStateTestReader _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IStateSwitchChainFolder _chains = chains ?? throw new ArgumentNullException(nameof(chains));

    public StateFold Fold(
        ImmutableArray<CilInstruction> instructions,
        int index,
        IReadOnlyDictionary<int, int> positions,
        MoveNextRewrite rewrite,
        StateSet states)
    {
        ArgumentNullException.ThrowIfNull(positions);
        ArgumentNullException.ThrowIfNull(rewrite);
        if (!_kept.Keeps(rewrite, index + 1)) return StateFold.Unmatched;
        var start = 0;
        var at = index + 1;
        if (_kept.Keeps(rewrite, at + 1) &&
            instructions[at] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var shift } } &&
            instructions[at + 1].Operation == CilOperation.Subtract)
        {
            start = shift;
            at += 2;
            if (!_kept.Keeps(rewrite, at)) return StateFold.Unmatched;
        }
        if (instructions[at].Operation == CilOperation.Duplicate) return _chains.Fold(instructions, index, at, rewrite, states, start);
        if (_tests.Read(instructions, at, rewrite, states, start) is not var (outcome, end)) return StateFold.Unmatched;
        if (outcome.Mixed) return StateFold.Kept;
        rewrite.Removed[index] = true;
        _dropper.Drop(rewrite, index + 1, end - (index + 1));
        if (outcome.Taken)
        {
            if (outcome.Target is not CilOperand.BranchTarget branch || !positions.ContainsKey(branch.Offset))
                return StateFold.Unmatched;
            rewrite.Replaced[index] = [Op(CilOperation.Branch, branch)];
        }
        return StateFold.Folded;
    }
}
