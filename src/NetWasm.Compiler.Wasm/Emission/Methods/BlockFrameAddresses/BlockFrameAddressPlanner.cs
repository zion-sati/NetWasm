// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

// A struct local's Wasm local holds its frame slot's address. Set at entry, the addresses of a method with thousands of
// struct locals are all alive at once, which no optimizer can share, and every call computes those of the paths it does not
// take. Where one block outside every loop has all of a local's uses, the address is set there. A method with a filter keeps
// its addresses at entry: a filter reads captured locals from the method's frame.
internal sealed class BlockFrameAddressPlanner(IFrameLocalUseReader uses, IPublishedLocalReader published, IStructuredLoopDepthMeasurer loopDepths) :
    IBlockFrameAddressPlanner
{
    private readonly IFrameLocalUseReader _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IPublishedLocalReader _published = published ?? throw new ArgumentNullException(nameof(published));
    private readonly IStructuredLoopDepthMeasurer _loopDepths = loopDepths ?? throw new ArgumentNullException(nameof(loopDepths));

    public BlockFrameAddressPlan Plan(StructuredMethod method, ValueFrameLayout layout, MethodRootMap roots, FilterEnvironmentLayout filterEnvironment)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(filterEnvironment);
        if (!filterEnvironment.IsEmpty || method.Blocks.Count < 2 ||
            layout.LocalOffsets.Keys.All(layout.SpilledScalarLocals.Contains))
        {
            return BlockFrameAddressPlan.Empty;
        }

        var owners = FindOwners(method, layout, roots);
        var depths = _loopDepths.Measure(method.Body);
        // A block the body does not list, one of a protected region, has no depth and keeps its addresses at entry.
        var placed = owners
            .Where(pair => pair.Value is { } block && block != method.EntryBlock &&
                depths.TryGetValue(block, out var depth) && depth == 0)
            .GroupBy(pair => pair.Value!.Value, pair => pair.Key)
            .ToImmutableDictionary(group => group.Key, group => group.Order().ToImmutableArray());
        return placed.IsEmpty ? BlockFrameAddressPlan.Empty : new(placed, [.. placed.Values.SelectMany(locals => locals)]);
    }

    // Each struct local's only block with a use, or null for one that several blocks use.
    private Dictionary<int, StructuredBlockId?> FindOwners(StructuredMethod method, ValueFrameLayout layout, MethodRootMap roots)
    {
        var owners = new Dictionary<int, StructuredBlockId?>();
        foreach (var (block, definition) in method.Blocks)
        {
            foreach (var local in definition.Instructions.SelectMany(instruction => _uses.Read(instruction, layout))
                         .Concat(_published.Read(definition, roots)))
            {
                if (!layout.LocalOffsets.ContainsKey(local) || layout.SpilledScalarLocals.Contains(local)) continue;
                if (!owners.TryAdd(local, block) && owners[local] != block) owners[local] = null;
            }
        }
        return owners;
    }
}
