// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Every offset a branch or a switch names: where control can arrive other than by falling through.
internal static class CilBranchTargets
{
    public static HashSet<int> Of(ImmutableArray<CilInstruction> instructions)
    {
        var targets = new HashSet<int>();
        foreach (var instruction in instructions)
        {
            switch (instruction.Operand)
            {
                case CilOperand.BranchTarget branch:
                    targets.Add(branch.Offset);
                    break;
                case CilOperand.SwitchTargets cases:
                    targets.UnionWith(cases.Offsets);
                    break;
            }
        }
        return targets;
    }
}
