// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// A catch or filter handler starts with its exception on the stack; a finally or fault handler with nothing.
internal sealed class HandlerStackReader : IHandlerStackReader
{
    public IReadOnlyDictionary<int, object?[]> Read(MethodBodyBlock body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var stacks = new Dictionary<int, object?[]>();
        foreach (var region in body.ExceptionRegions)
        {
            stacks[region.HandlerOffset] = region.Kind is ExceptionRegionKind.Catch or ExceptionRegionKind.Filter ? [null] : [];
            if (region.Kind == ExceptionRegionKind.Filter)
                stacks[region.FilterOffset] = [null];
        }
        return stacks;
    }
}
