// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// The decoder writes a switch as a chain (CilSwitchLowerer): `dup; ldc.i4 c; bne.un next; pop; br case` for each case,
// then `pop`. A case no state takes goes, so nothing kept branches to the resume block of an await whose state the
// machine no longer has. Cost: a lookup per case.
internal sealed class StateSwitchChainFolder(IInstructionDropper dropper, IKeptInstructionDecider kept) : IStateSwitchChainFolder
{
    private readonly IInstructionDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));
    private readonly IKeptInstructionDecider _kept = kept ?? throw new ArgumentNullException(nameof(kept));

    public StateFold Fold(ImmutableArray<CilInstruction> instructions, int index, int at, MoveNextRewrite rewrite, StateSet states, int start)
    {
        ArgumentNullException.ThrowIfNull(rewrite);
        ArgumentNullException.ThrowIfNull(states);
        var links = new List<(int At, int Constant, CilOperand Target)>();
        var position = at;
        while (_kept.Keeps(rewrite, position + 4) && instructions[position].Operation == CilOperation.Duplicate)
        {
            if (instructions[position + 1] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } ||
                instructions[position + 2] is not { Operation: CilOperation.BranchIfNotEqual, Operand: CilOperand.BranchTarget { Offset: var next } } ||
                next != instructions[position + 5 < instructions.Length ? position + 5 : position].Offset ||
                instructions[position + 3].Operation != CilOperation.Pop ||
                instructions[position + 4] is not { Operation: CilOperation.Branch, Operand: var target })
            {
                return StateFold.Unmatched;
            }
            links.Add((position, constant, target));
            position += 5;
        }
        if (links.Count == 0 || !_kept.Keeps(rewrite, position) || instructions[position].Operation != CilOperation.Pop) return StateFold.Unmatched;
        // A case is taken by the state it names, unless an earlier case names the same one; distinct states take
        // distinct cases, so all take the same one only when there is one state.
        var used = new bool[links.Count];
        var named = new HashSet<int>();
        var taken = 0;
        var last = -1;
        for (var link = 0; link < links.Count; link++)
        {
            if (!named.Add(links[link].Constant) || !states.Contains(unchecked(links[link].Constant + start))) continue;
            used[link] = true;
            taken++;
            last = link;
        }
        if (taken == 0 || (taken == 1 && states.Count == 1))
        {
            rewrite.Removed[index] = true;
            _dropper.Drop(rewrite, index + 1, position - index);
            if (taken == 1) rewrite.Replaced[index] = [Op(CilOperation.Branch, links[last].Target)];
            return StateFold.Folded;
        }
        for (var link = 0; link < links.Count; link++)
        {
            if (!used[link]) Array.Fill(rewrite.Removed, true, links[link].At, 5);
        }
        return StateFold.Kept;
    }
}
