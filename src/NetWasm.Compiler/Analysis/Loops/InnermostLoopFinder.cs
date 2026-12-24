// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A loop a rewrite can give a prologue that runs once before it: Back is its backward conditional branch to Head, and
// no other branch inside it goes back into it, so it is innermost. It is entered at Entry: its head, which the
// instruction before falls into, or its condition, which an unconditional jump just before the head reaches.
// Redirects are the other branches from outside to that condition, which reach it through the jump once they are sent
// there; nothing else from outside lands in the loop.
internal sealed record InnermostLoop(int Head, int Back, int Entry, ImmutableArray<int> Redirects);

internal interface IInnermostLoopFinder
{
    // The body's innermost loops in the order of their backward branches.
    ImmutableArray<InnermostLoop> Find(MethodBranchLayout layout);
}

internal sealed class InnermostLoopFinder : IInnermostLoopFinder
{
    public ImmutableArray<InnermostLoop> Find(MethodBranchLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var instructions = layout.Instructions;
        var loops = ImmutableArray.CreateBuilder<InnermostLoop>();
        for (var back = 1; back < instructions.Length; back++)
        {
            if (!IsConditionalBranch(instructions[back]) || layout.Targets[back] is not (> 0 and var head) || head >= back ||
                Entry(layout, head, back) is not { } entry ||
                Redirects(layout, head, back, entry) is not { } redirects)
            {
                continue;
            }
            loops.Add(new(head, back, entry, redirects));
        }
        return loops.ToImmutable();
    }

    // Where the loop is entered: its condition, which an unconditional jump just before the head reaches, or else its
    // head; null for a jump elsewhere. A head the instruction before cannot fall into, and nothing outside branches to,
    // is never reached, so its rewrite changes nothing.
    private static int? Entry(MethodBranchLayout layout, int head, int back) =>
        layout.Instructions[head - 1].Operation == CilOperation.Branch
            ? layout.Targets[head - 1] is var condition && condition > head && condition <= back ? condition : null
            : head;

    // The branches outside the loop, other than the jump before its head, that enter it at its condition, when nothing
    // else outside branches into it and nothing inside it branches back short of the head; null otherwise. Nothing
    // outside may branch into a loop entered at its head, which the prologue after the instruction before it would
    // miss. The scan runs down from the backward branch, reading each instruction's branch and the branches that land
    // on it, and stops at the first branch going back into the loop: a loop around another stops at the inner one's
    // backward branch, so each instruction is read for the innermost loop holding it.
    private static ImmutableArray<int>? Redirects(MethodBranchLayout layout, int head, int back, int entry)
    {
        var redirects = new List<int>();
        for (var index = back; index >= head; index--)
        {
            var target = layout.Targets[index];
            if (index != back && target >= head && target < index) return null;
            if (!layout.Sources.TryGetValue(index, out var sources)) continue;
            foreach (var source in sources)
            {
                if (source >= head && source <= back) continue;
                if (entry == head || index != entry) return null;
                if (source != head - 1) redirects.Add(source);
            }
        }
        return [.. redirects];
    }

    // brtrue to ble.un, which CilOperation lists in a row.
    private static bool IsConditionalBranch(CilInstruction instruction) =>
        instruction.Operation is >= CilOperation.BranchIfTrue and <= CilOperation.BranchIfLessThanOrEqualUnsigned;
}
