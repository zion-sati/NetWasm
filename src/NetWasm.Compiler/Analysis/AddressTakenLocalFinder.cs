// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class AddressTakenLocalFinder : IAddressTakenLocalFinder
{
    public IReadOnlySet<int> Find(CilMethodBody body) => body.Instructions
        .Where(instruction => instruction.Operation == CilOperation.LoadLocalAddress)
        .Select(instruction => ((CilOperand.Index)instruction.Operand).Value)
        .ToHashSet();
}
