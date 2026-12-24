// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class ReenteredRegionRemapper : IReenteredRegionRemapper
{
    public ImmutableArray<CilExceptionRegion> Remap(
        ImmutableArray<CilExceptionRegion> regions,
        TryEntryPlan plan,
        TryEntryPlacement placement)
    {
        return [.. regions.Select(region =>
        {
            var tryStart = Start(ExceptionZone.TryOf(region));
            var handlerStart = Start(ExceptionZone.HandlerOf(region));
            return region with
            {
                TryOffset = tryStart,
                TryLength = End(region.TryOffset + region.TryLength) - tryStart,
                HandlerOffset = handlerStart,
                HandlerLength = End(region.HandlerOffset + region.HandlerLength) - handlerStart,
                FilterOffset = ExceptionZone.FilterOf(region) is { } filter ? Start(filter) : null,
            };
        })];

        // An entered try starts just after its entry point; a block enclosing an entered try that starts where it does
        // starts at that try's entry point, outside the try; a block nested in it starts after it.
        int Start(ExceptionZone block)
        {
            foreach (var zone in plan.TriesAt.GetValueOrDefault(block.Start, []))
            {
                if (zone == block) return placement.Entries[zone] + 1;
                if (block.End > zone.End) return placement.Entries[zone];
            }
            return placement.Starts[block.Start];
        }

        // A block ending where an entered try starts ends before its entry point.
        int End(int blockEnd) =>
            plan.TriesAt.TryGetValue(blockEnd, out var starting) ? placement.Entries[starting[0]] : placement.Starts[blockEnd];
    }
}
