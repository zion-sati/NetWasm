// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class NonFallthroughEntryFinder : INonFallthroughEntryFinder
{
    public IReadOnlySet<int> Find(CilMethodBody body)
    {
        var result = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget target)
            {
                result.Add(target.Offset);
            }
        }

        foreach (var region in body.ExceptionRegions)
        {
            result.Add(region.TryOffset);
            result.Add(region.TryOffset + region.TryLength);
            result.Add(region.HandlerOffset);
            result.Add(region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is { } filterOffset)
            {
                result.Add(filterOffset);
            }
        }

        return result;
    }
}
