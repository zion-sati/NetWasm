// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FlagVersioning;

// The loops a jump enters at their condition, and those entered only at their head, where the condition is: a loop a
// protected block starts with is one, as only falling into it enters the block.
internal sealed class VersionedLoopFinder(IJumpEnteredLoopFinder jumps) : IVersionedLoopFinder
{
    private readonly IJumpEnteredLoopFinder _jumps = jumps ?? throw new ArgumentNullException(nameof(jumps));

    public IReadOnlyList<ShapedLoop> Find(ImmutableArray<CilInstruction> instructions, IReadOnlyDictionary<int, int> indices, int copyBudget)
    {
        ArgumentNullException.ThrowIfNull(indices);
        var branches = Enumerable.Range(0, instructions.Length).Where(index => instructions[index].Operand is CilOperand.BranchTarget)
            .Select(index => (Source: index, Target: indices[((CilOperand.BranchTarget)instructions[index].Operand).Offset])).ToArray();
        var emitted = LoopCopyCost.EmittedBefore(instructions);
        var headed = branches.Where(static branch => branch.Target <= branch.Source).GroupBy(static branch => branch.Target, static branch => branch.Source)
            .Select(static loop => (Head: loop.Key, Back: loop.Max()))
            .Where(loop => emitted[loop.Back + 1] - emitted[loop.Head] <= copyBudget && !branches.Any(branch =>
                branch.Target > loop.Head && branch.Target <= loop.Back && (branch.Source < loop.Head || branch.Source > loop.Back)))
            .Select(static loop => new ShapedLoop(loop.Head, loop.Head, loop.Back, [], Nested: false));
        return [.. _jumps.Find(instructions, indices, copyBudget).Concat(headed).OrderBy(static loop => loop.Head).ThenByDescending(static loop => loop.Back)];
    }
}
