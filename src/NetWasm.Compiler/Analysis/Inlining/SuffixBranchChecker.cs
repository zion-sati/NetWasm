// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining;

internal sealed class SuffixBranchChecker : ISuffixBranchChecker
{
    public bool IsBranchedInto(CilMethodBody body, ImmutableArray<CilInstruction> suffix)
    {
        ArgumentNullException.ThrowIfNull(body);
        var suffixOffsets = suffix
            .Select(static instruction => instruction.Offset)
            .ToHashSet();
        return body.Instructions.Any(instruction =>
            instruction.Operand is CilOperand.BranchTarget target && suffixOffsets.Contains(target.Offset));
    }
}
