// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

// The loops of the shape, within the budget: a branch back at `back` to `head`, `br condition` just before the head
// with the condition inside, and every other branch from outside into the loop a branch to its condition. Branches
// are sorted by target, so each loop finds the branches into it by binary search; a loop holds another where a branch
// inside it other than its own goes back to a point inside it.
internal sealed class JumpEnteredLoopFinder : IJumpEnteredLoopFinder
{
    public IReadOnlyList<ShapedLoop> Find(
        ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int copyBudget)
    {
        var loops = new List<ShapedLoop>();
        if (!instructions.Any(static instruction => instruction.Operation == CilOperation.Branch)) return loops;
        var branches = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operand is CilOperand.BranchTarget)
            .Select(index => (Target: indices[((CilOperand.BranchTarget)instructions[index].Operand).Offset], Source: index))
            .OrderBy(static branch => branch.Target)
            .ToArray();
        var emitted = LoopCopyCost.EmittedBefore(instructions);
        for (var back = 2; back < instructions.Length; back++)
        {
            if (instructions[back] is not { Operand: CilOperand.BranchTarget { Offset: var headOffset } } ||
                indices[headOffset] is var head && (head < 1 || head >= back) ||
                instructions[head - 1] is not
                { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var conditionOffset } } ||
                indices[conditionOffset] is var condition && (condition <= head || condition > back) ||
                emitted[back + 1] - emitted[head] > copyBudget)
            {
                continue;
            }
            var entries = new List<int>();
            var nested = false;
            var shaped = true;
            for (var at = FirstTarget(branches, head); at < branches.Length && branches[at].Target <= back; at++)
            {
                var (target, source) = branches[at];
                if (source >= head && source <= back)
                {
                    nested |= source != back && target <= source;
                    continue;
                }
                if (target != condition)
                {
                    shaped = false;
                    break;
                }
                if (source != head - 1) entries.Add(source);
            }
            if (shaped) loops.Add(new(head, condition, back, [.. entries], nested));
        }
        return loops;
    }

    private static int FirstTarget((int Target, int Source)[] branches, int target)
    {
        var (low, high) = (0, branches.Length);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (branches[middle].Target < target) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
