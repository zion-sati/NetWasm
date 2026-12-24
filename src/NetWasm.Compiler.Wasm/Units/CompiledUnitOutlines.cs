// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// Defers structuring for methods whose units are expected to be reused: the unit's input
/// matches and it recorded the method's exception groups. Planning reads such a method's
/// instructions and exception groups only, so its outline carries those; if the unit turns
/// out stale when queries are checked, the method is structured then.
/// </summary>
internal sealed class CompiledUnitOutlines(
    CompiledUnitState state,
    FrozenDictionary<string, MethodRootMap> rootMaps,
    BranchPrefixDuplicationPolicy branchPrefixDuplication,
    DispatcherEliminationPolicy dispatcherElimination,
    IMethodOutlineBuilder builder) : IMethodOutlineProvider
{
    private readonly IMethodOutlineBuilder _builder = builder ?? throw new ArgumentNullException(nameof(builder));

    public StructuredMethod? Outline(ManagedMethodBody method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var identity = method.Method.CanonicalName;
        if (!rootMaps.TryGetValue(identity, out var rootMap))
            return null;
        ImmutableArray<UnitExceptionGroup> groups;
        // A store another process replaced or damaged costs reuse, never the compile.
        try
        {
            if (state.Store.Find(identity) is not { } location)
                return null;
            var unit = state.Store.Segments[location.Segment]!.Record(location.Offset);
            if (!unit.HasExceptionGroups || state.Inputs.Of(identity, rootMap) is not { } input || input != unit.Input)
                return null;
            groups = unit.ExceptionGroups();
        }
        catch (InvalidDataException)
        {
            return null;
        }
        var outline = _builder.Build(method, groups, new(method, branchPrefixDuplication, dispatcherElimination));
        if (outline is not null) System.Threading.Interlocked.Increment(ref state.Outlined);
        return outline;
    }
}

internal interface IMethodOutlineProviderFactory
{
    // Outlines for the methods whose units this compile expects to reuse.
    IMethodOutlineProvider Create(
        CompiledUnitState units,
        IReadOnlyDictionary<EntityKey, ManagedMethodBody> methods,
        IReadOnlyDictionary<EntityKey, MethodRootMap> rootMaps,
        IReadOnlyDictionary<string, MethodRootMap> constructedRootMaps,
        BranchPrefixDuplicationPolicy branchPrefixDuplication,
        DispatcherEliminationPolicy dispatcherElimination);
}

internal sealed class CompiledUnitOutlinesFactory(IMethodOutlineBuilder builder) : IMethodOutlineProviderFactory
{
    private readonly IMethodOutlineBuilder _builder = builder ?? throw new ArgumentNullException(nameof(builder));

    public IMethodOutlineProvider Create(
        CompiledUnitState units,
        IReadOnlyDictionary<EntityKey, ManagedMethodBody> methods,
        IReadOnlyDictionary<EntityKey, MethodRootMap> rootMaps,
        IReadOnlyDictionary<string, MethodRootMap> constructedRootMaps,
        BranchPrefixDuplicationPolicy branchPrefixDuplication,
        DispatcherEliminationPolicy dispatcherElimination)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(rootMaps);
        ArgumentNullException.ThrowIfNull(constructedRootMaps);
        // Root maps by method identity, as units name methods.
        var byIdentity = new Dictionary<string, MethodRootMap>(methods.Count + constructedRootMaps.Count,
            StringComparer.Ordinal);
        foreach (var (key, method) in methods)
        {
            if (rootMaps.TryGetValue(key, out var rootMap)) byIdentity[method.Method.CanonicalName] = rootMap;
        }
        foreach (var (name, rootMap) in constructedRootMaps) byIdentity[name] = rootMap;
        return new CompiledUnitOutlines(units, byIdentity.ToFrozenDictionary(StringComparer.Ordinal),
            branchPrefixDuplication, dispatcherElimination, _builder);
    }
}
