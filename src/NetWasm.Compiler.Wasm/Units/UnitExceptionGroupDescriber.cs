// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>Describes a structured method's exception groups as units keep them.</summary>
internal sealed class UnitExceptionGroupDescriber(IExceptionGroupEnumerator exceptionGroups) : IUnitExceptionGroupDescriber
{
    private readonly IExceptionGroupEnumerator _exceptionGroups =
        exceptionGroups ?? throw new ArgumentNullException(nameof(exceptionGroups));

    // The groups in the order planning reads them, each clause named by its body exception
    // region; null when a group has a filter or a clause that is not one region.
    public ImmutableArray<UnitExceptionGroup>? Describe(StructuredMethod method, ImmutableArray<CilExceptionRegion> regions)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (method.ExceptionGroups.IsEmpty) return [];
        var groups = ImmutableArray.CreateBuilder<UnitExceptionGroup>(method.ExceptionGroups.Count);
        foreach (var id in _exceptionGroups.Enumerate(method))
        {
            var group = method.ExceptionGroups[id];
            var clauses = ImmutableArray.CreateBuilder<int>(group.Clauses.Length);
            foreach (var clause in group.Clauses)
            {
                if (clause.Kind == CilExceptionRegionKind.Filter || clause.FilterBody is not null) return null;
                var region = RegionOf(group, clause, regions);
                if (region < 0) return null;
                clauses.Add(region);
            }
            groups.Add(new(id.Value, group.Parent?.Value ?? -1, group.TryOffset, group.TryLength,
                clauses.MoveToImmutable()));
        }
        return groups.Count == method.ExceptionGroups.Count ? groups.MoveToImmutable() : null;
    }

    private static int RegionOf(
        StructuredExceptionGroup group, StructuredExceptionClause clause, ImmutableArray<CilExceptionRegion> regions)
    {
        for (var index = 0; index < regions.Length; index++)
        {
            var region = regions[index];
            if (region.Kind == clause.Kind && region.TryOffset == group.TryOffset &&
                region.TryLength == group.TryLength && region.HandlerOffset == clause.HandlerOffset &&
                region.HandlerLength == clause.HandlerLength && Nullable.Equals(region.CatchType, clause.CatchType) &&
                Nullable.Equals(region.FilterOffset, clause.FilterOffset) &&
                Equals(region.CatchTypeIdentity, clause.CatchTypeIdentity))
            {
                return index;
            }
        }
        return -1;
    }
}
