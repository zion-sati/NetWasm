// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class ValueTypeFieldReadRewriter(
    INonFallthroughEntryFinder entries,
    IValueTypeAddressLoadSelector addressLoads) : IMethodRewriteRule
{
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IValueTypeAddressLoadSelector _addressLoads =
        addressLoads ?? throw new ArgumentNullException(nameof(addressLoads));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);

        var instructions = body.Instructions.ToArray();
        if (instructions.Length < 2)
        {
            return body;
        }

        var nonFallthroughEntries = _entries.Find(body);
        var changed = false;
        for (var index = 0; index + 1 < instructions.Length; index++)
        {
            var valueLoad = instructions[index];
            var fieldLoad = instructions[index + 1];
            if (fieldLoad.Operation != CilOperation.LoadField ||
                valueLoad.NextOffset != fieldLoad.Offset ||
                nonFallthroughEntries.Contains(fieldLoad.Offset) ||
                _addressLoads.Select(body, valueLoad) is not { } addressLoad)
            {
                continue;
            }

            instructions[index] = valueLoad with { Operation = addressLoad };
            changed = true;
        }

        return changed ? body with { Instructions = [.. instructions] } : body;
    }
}
