// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Instructions hold no switch (decoding lowers one to branches), so branches name every target.
internal sealed class BranchTargetFinder : IBranchTargetFinder
{
    public IReadOnlySet<int> Find(ImmutableArray<CilInstruction> instructions)
    {
        var targets = new HashSet<int>();
        foreach (var instruction in instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget branch) targets.Add(branch.Offset);
        }
        return targets;
    }
}
