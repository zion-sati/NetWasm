// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

// A span assigned once, from RVA data, outside any protected region or handler, so a handler never observes the local
// before its assignment.
internal sealed class RvaSpanDefinitionFinder : IRvaSpanDefinitionFinder
{
    public IReadOnlyDictionary<int, RvaSpanDefinition> Find(CilMethodBody body, IReadOnlySet<int> entries)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entries);
        var instructions = body.Instructions;
        var stores = instructions
            .Where(static instruction => instruction is
            {
                Operation: CilOperation.StoreLocal,
                Operand: CilOperand.Index,
            })
            .GroupBy(static instruction => ((CilOperand.Index)instruction.Operand).Value)
            .ToDictionary(static group => group.Key, static group => group.Count());
        var definitions = new Dictionary<int, RvaSpanDefinition>();
        for (var index = 1; index < instructions.Length; index++)
        {
            if (instructions[index - 1] is not
                {
                    Operation: CilOperation.CreateReadOnlySpanFromRva,
                    Operand: CilOperand.ReadOnlySpanData view,
                } ||
                instructions[index] is not
                {
                    Operation: CilOperation.StoreLocal,
                    Operand: CilOperand.Index { Value: var local },
                } store ||
                entries.Contains(store.Offset) ||
                stores[local] != 1 ||
                !body.LocalSignatureTypes[local].Equals(view.SpanType) ||
                body.ExceptionRegions.Any(region => Protects(region, store.Offset)))
            {
                continue;
            }
            definitions.Add(local, new(index - 1, index, view));
        }
        return definitions;
    }

    private static bool Protects(CilExceptionRegion region, int offset) =>
        offset >= region.TryOffset && offset < region.TryOffset + region.TryLength ||
        offset >= region.HandlerOffset && offset < region.HandlerOffset + region.HandlerLength ||
        region.FilterOffset is int filter && offset >= filter && offset < region.HandlerOffset;
}
