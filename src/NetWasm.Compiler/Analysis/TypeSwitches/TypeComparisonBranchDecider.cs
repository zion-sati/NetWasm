// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A comparison tested by the brtrue or brfalse after it: the answer it now pushes decides the branch, which becomes a br or
// goes, with the answer. A beq or bne.un decides itself (TypeComparisonSite.Unequal).
internal sealed class TypeComparisonBranchDecider : ITypeComparisonBranchDecider
{
    public void Decide(ImmutableArray<CilInstruction>.Builder instructions, TypeComparisonSite site)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(site);
        var answer = site.Indexes[^1];
        if (site.Branch < 0 || site.Branch == answer) return;
        if (instructions[answer] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } })
        {
            throw new InvalidOperationException(
                $"The comparison with typeof({site.Type.CanonicalName}) tested at index {site.Branch} answers no constant.");
        }
        var branch = instructions[site.Branch];
        var taken = (branch.Operation == CilOperation.BranchIfTrue) == (value != 0);
        instructions[answer] = instructions[answer] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        instructions[site.Branch] = taken
            ? branch with { Operation = CilOperation.Branch }
            : branch with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
    }
}
