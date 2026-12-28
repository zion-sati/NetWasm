// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

internal sealed class LocalFieldLoadReader : ILocalFieldLoadReader
{
    // More fields than a loop has use for in locals.
    internal const int MaximumLoads = 16;

    public ImmutableArray<LocalFieldLoad> Read(MethodBranchLayout layout, int end)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var loads = new List<LocalFieldLoad>();
        while (loads.Count < MaximumLoads && Last(layout, end) is { } load &&
            loads.All(later => later.Local != load.Local && later.Variable != load.Local && later.Local != load.Variable))
        {
            loads.Insert(0, load);
            end -= load.Code.Length;
            if (IsLandedOn(layout, end)) break;
        }
        return [.. loads];
    }

    private static LocalFieldLoad? Last(MethodBranchLayout layout, int end)
    {
        var code = layout.Instructions;
        if (end < 3 || code[end - 1] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } ||
            code[end - 2].Operation != CilOperation.LoadField)
        {
            return null;
        }
        var start = end - 3;
        while (start > 0 && code[start].Operation == CilOperation.LoadFieldAddress) start--;
        return code[start] is { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var variable } } && variable != local &&
            !Enumerable.Range(start + 1, end - start - 1).Any(index => IsLandedOn(layout, index))
            ? new(variable, local, code[start..end])
            : null;
    }

    private static bool IsLandedOn(MethodBranchLayout layout, int index) => layout.Landings.Contains(layout.Instructions[index].Offset);
}
