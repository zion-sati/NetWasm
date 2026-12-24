// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Each instruction pops only what the ones before it in the expression pushed, and one value is left: `ldloc n` or
// `ldloc n; ldc.i4 1; sub` stands alone, while the `ldc.i4 3; add; ldloc n` after the counter of `i + 3 < n` adds to the
// counter below it. An instruction whose stack effect the opcode alone does not give (a call) or that branches is not
// followed, and the expression does not stand alone.
internal sealed class StandaloneExpressionClassifier : IStandaloneExpressionClassifier
{
    public bool IsStandalone(ImmutableArray<CilInstruction> expression)
    {
        var depth = 0;
        foreach (var instruction in expression)
        {
            if (instruction.Operand is CilOperand.BranchTarget or CilOperand.SwitchTargets ||
                CilStackEffects.Of(instruction) is not var (pops, pushes) || pops > depth)
            {
                return false;
            }
            depth += pushes - pops;
        }
        return depth == 1;
    }
}
