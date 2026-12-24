// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class BranchEntryCounter : IBranchEntryCounter
{
    public IReadOnlyDictionary<int, int> Count(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var entries = new Dictionary<int, int>();
        void Add(int offset) => entries[offset] = entries.GetValueOrDefault(offset) + 1;
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget target)
            {
                Add(target.Offset);
            }
        }
        foreach (var region in body.ExceptionRegions)
        {
            // A region boundary counts as an entry twice, so no chain may contain one.
            foreach (var offset in new[] { region.TryOffset, region.TryOffset + region.TryLength,
                region.HandlerOffset, region.HandlerOffset + region.HandlerLength })
            {
                Add(offset);
                Add(offset);
            }
            if (region.FilterOffset is { } filter)
            {
                Add(filter);
                Add(filter);
            }
        }
        return entries;
    }
}
