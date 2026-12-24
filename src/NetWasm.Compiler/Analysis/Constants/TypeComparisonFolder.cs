// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A comparison of the named type with typeof(U) right after it, `ldtoken U; MaterializeType; ceq` or the inlined
// Type equality through two temporaries (`stloc a; stloc b; ldloc b; ldloc a; ceq`, each read only there): the
// receiver keeps its check, the type is popped, and the comparison is the constant its answer is, which the
// specializer's branch folding then takes.
internal sealed class TypeComparisonFolder : ITypeComparisonFolder
{
    public void Fold(
        ImmutableArray<CilInstruction> instructions,
        ImmutableArray<CilInstruction>.Builder rewritten,
        int index,
        CliTypeIdentity exact,
        IReadOnlySet<int> targets)
    {
        var at = index + 1;
        if (at + 2 >= instructions.Length ||
            instructions[at] is not { Operation: CilOperation.LoadTypeToken, Operand: CilOperand.TypeIdentity { Value: var other } } ||
            instructions[at + 1].Operation != CilOperation.MaterializeType ||
            other.ContainsGenericParameters)
        {
            return;
        }
        var comparison = at + 2;
        if (instructions[comparison] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var first } } &&
            comparison + 4 < instructions.Length &&
            instructions[comparison + 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var second } } &&
            instructions[comparison + 2] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var secondRead } } &&
            instructions[comparison + 3] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var firstRead } } &&
            first != second && secondRead == second && firstRead == first &&
            References(instructions, first) == 2 && References(instructions, second) == 2)
        {
            comparison += 4;
        }
        if (instructions[comparison].Operation != CilOperation.CompareEqual) return;
        for (var inside = index + 1; inside <= comparison; inside++)
        {
            if (targets.Contains(instructions[inside].Offset)) return;
        }
        rewritten[at] = instructions[at] with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
        for (var gone = at + 1; gone < comparison; gone++)
        {
            rewritten[gone] = instructions[gone] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
        rewritten[comparison] = instructions[comparison] with
        {
            Operation = CilOperation.LoadInt32,
            Operand = new CilOperand.ConstantI4(other.CanonicalName == exact.CanonicalName ? 1 : 0),
        };
    }

    private static int References(ImmutableArray<CilInstruction> instructions, int local) =>
        instructions.Count(instruction => instruction is
        {
            Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
            Operand: CilOperand.Index { Value: var index },
        } && index == local);
}
