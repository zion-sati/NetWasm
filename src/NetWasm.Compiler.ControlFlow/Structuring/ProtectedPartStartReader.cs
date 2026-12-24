// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// ExceptionGroupStructurer gives each group's children in try order, each starting within the group's try.
internal sealed class ProtectedPartStartReader : IProtectedPartStartReader
{
    public int[] Read(NestedFlowGroup group)
    {
        int[] starts = [group.Source.TryOffset, .. group.ProtectedChildren.Select(child => child.TryOffset)];
        for (var part = 1; part < starts.Length; part++)
        {
            if (starts[part - 1] > starts[part])
            {
                throw new InvalidOperationException("A protected block's nested groups come in try order.");
            }
        }
        return starts;
    }
}
