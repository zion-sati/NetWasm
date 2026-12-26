// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Builds the outline that stands in for a method until it must be structured.</summary>
internal sealed class MethodOutlineBuilder : IMethodOutlineBuilder
{
    private static readonly StructuredSequence Empty = new([]);

    // A method that stands in for its structured form until it must be emitted: its header,
    // and its exception groups without bodies; null when the groups do not fit the body.
    public StructuredMethod? Build(ManagedMethodBody method, ImmutableArray<UnitExceptionGroup> groups, StructuredMethodOutline outline)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(outline);
        var regions = method.Facts.ExceptionRegions;
        var built = ImmutableArray.CreateBuilder<StructuredExceptionGroup>(groups.Length);
        var ids = new HashSet<int>();
        foreach (var group in groups)
        {
            if (!ids.Add(group.Id)) return null;
            var clauses = ImmutableArray.CreateBuilder<StructuredExceptionClause>(group.Regions.Length);
            foreach (var index in group.Regions)
            {
                if ((uint)index >= (uint)regions.Length) return null;
                var region = regions[index];
                if (region.Kind == CilExceptionRegionKind.Filter) return null;
                clauses.Add(new(region.Kind, region.HandlerOffset, region.HandlerLength, region.CatchType,
                    region.FilterOffset, Empty, null)
                {
                    CatchTypeIdentity = region.CatchTypeIdentity,
                    PassThroughLocal = region.PassThroughLocal,
                    HandlerBlock = new(-1),
                });
            }
            built.Add(new(new(group.Id), group.Parent < 0 ? null : new(group.Parent), group.TryOffset,
                group.TryLength, [], clauses.MoveToImmutable(), [], null, null));
        }
        return outline.StandIn(built.MoveToImmutable());
    }
}
