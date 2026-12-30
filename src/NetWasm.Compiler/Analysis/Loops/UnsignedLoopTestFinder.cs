// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal sealed class UnsignedLoopTestFinder : IUnsignedLoopTestFinder
{
    public IReadOnlySet<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return body.Instructions
            .Where(static instruction => instruction is { Operation: CilOperation.BranchIfLessThanUnsigned, Operand: CilOperand.BranchTarget { Offset: var start } } &&
                start <= instruction.Offset)
            .Select(static test => test.Offset).ToHashSet();
    }
}
