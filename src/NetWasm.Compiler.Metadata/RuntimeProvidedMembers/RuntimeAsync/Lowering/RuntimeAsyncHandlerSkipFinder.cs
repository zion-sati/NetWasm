// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncHandlerSkipFinder : IRuntimeAsyncHandlerSkipFinder
{
    // Those of each protected block that holds an await. Desktop's suspension code runs outside every protected block of
    // the method (async.cpp's CreateSuspensionBlock clears its block's try and handler indexes), so only the method's catch
    // sees such a throw, as the Task-returning thunk's does.
    public IReadOnlyDictionary<int, RuntimeAsyncHandlerSkip> Find(
        CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites, IReadOnlyDictionary<int, CilBodyLabel> labels)
    {
        var siteOffsets = RuntimeAsyncSiteOffsets.Of(sites);
        var skips = new Dictionary<int, RuntimeAsyncHandlerSkip>();
        Dictionary<int, int>? lastBefore = null;
        foreach (var region in body.ExceptionRegions)
        {
            if (!RuntimeAsyncSiteOffsets.Any(siteOffsets, region.TryOffset, region.TryOffset + region.TryLength)) continue;
            if (region.FilterOffset is not { } filter)
            {
                skips[region.HandlerOffset] = new(region.Kind, null);
                continue;
            }
            // The filter's last instruction, its endfilter, ends where the handler starts.
            lastBefore ??= body.Instructions.ToDictionary(instruction => instruction.NextOffset, instruction => instruction.Offset);
            skips[filter] = new(CilExceptionRegionKind.Filter, labels[lastBefore[region.HandlerOffset]]);
        }
        return skips;
    }
}
