// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ControlTargetFinder : IControlTargetFinder
{
    public IReadOnlySet<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var offsets = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget branch)
            {
                offsets.Add(branch.Offset);
            }
        }
        foreach (var region in body.ExceptionRegions)
        {
            offsets.Add(region.TryOffset);
            offsets.Add(region.HandlerOffset);
            if (region.FilterOffset is int filter)
            {
                offsets.Add(filter);
            }
        }
        return offsets;
    }
}
