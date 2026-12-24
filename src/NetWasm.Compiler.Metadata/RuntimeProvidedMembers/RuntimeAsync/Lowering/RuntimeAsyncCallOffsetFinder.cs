// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncCallOffsetFinder : IRuntimeAsyncCallOffsetFinder
{
    public RuntimeAsyncCallOffsets Find(CilMethodBody body, RuntimeAsyncSiteSplit split)
    {
        var sites = split.Suspending;
        var direct = sites.Where(site => site.DirectCallOffset is not null)
            .Select(site => site.DirectCallOffset!.Value)
            .ToHashSet();
        var dropped = sites.SelectMany(site => site.DroppedOffsets).ToHashSet();
        // A completing await keeps its direct call, and drops what configured the call's task, as any direct await.
        direct.UnionWith(split.Completing.Values.Select(site => site.DirectCallOffset!.Value));
        dropped.UnionWith(split.Completing.Values.SelectMany(site => site.DroppedOffsets));
        var virtualCalls = sites.Where(site => site.VirtualCallOffset is not null)
            .Select(site => site.VirtualCallOffset!.Value)
            .ToHashSet();
        // The filters and handlers of each protected block that holds a direct call, where what the throw interrupted is
        // dropped (RuntimeAsync.DropInterrupted): a request the callee never took (the call threw first), or a suspension
        // being built (the callee's suspension code threw). They run before any other code once such a call throws.
        var requests = direct.Concat(virtualCalls).Order().ToArray();
        var clears = body.ExceptionRegions
            .Where(region => RuntimeAsyncSiteOffsets.Any(requests, region.TryOffset, region.TryOffset + region.TryLength))
            .SelectMany(region => region.FilterOffset is { } filter
                ? new[] { region.HandlerOffset, filter }
                : new[] { region.HandlerOffset })
            .ToHashSet();
        return new(direct, virtualCalls, dropped, clears);
    }
}
