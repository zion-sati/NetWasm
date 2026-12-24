// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

// Erasure keeps the terminators that shape unreachable blocks; they never run, so they throw nothing: only an instruction with
// entry stacks is asked what it can throw. The stores this final body makes into arrays of their exact element type are
// found on its own entry stacks, as emission finds them; the proof is discovery's alone. A handler runs only when its try
// holds reachable code: the structurer lays out no other region.
internal sealed class GroupedExceptionFinder(
    IArrayStoreProver arrayStores,
    IImplicitExceptionDiscovery exceptionDiscovery) : IGroupedExceptionFinder
{
    private readonly IArrayStoreProver _arrayStores = arrayStores ?? throw new ArgumentNullException(nameof(arrayStores));
    private readonly IImplicitExceptionDiscovery _exceptionDiscovery = exceptionDiscovery ?? throw new ArgumentNullException(nameof(exceptionDiscovery));

    public GroupedExceptions Find(ManagedMethodBody body, TypeSwitchPartition? partition, int groupCount)
    {
        ArgumentNullException.ThrowIfNull(body);
        var graph = body.ControlFlow.Graph;
        var exceptions = Parts<ReachabilityExceptionRequirement>(groupCount);
        var proved = _arrayStores.Prove(body.Body, body.ControlFlow.InstructionEntryStacks);
        var indexes = partition is null ? null : new Dictionary<int, int>(body.Body.Instructions.Length);
        for (var index = 0; index < body.Body.Instructions.Length; index++)
        {
            var instruction = body.Body.Instructions[index];
            indexes?.Add(instruction.Offset, index);
            if (!body.ControlFlow.InstructionEntryStacks.ContainsKey(instruction.Offset)) continue;
            exceptions[partition is null ? 0 : partition.Instructions[index]].AddRange(_exceptionDiscovery.Discover(proved, instruction));
        }
        var regions = Parts<CilExceptionRegion>(groupCount);
        foreach (var region in body.Body.ExceptionRegions)
        {
            if (!graph.ReachableBlocks.Contains(graph.GetBlockAtOffset(region.HandlerOffset).Index)) continue;
            regions[partition is null ? 0 : partition.Instructions[indexes![region.HandlerOffset]]].Add(region);
        }
        return new([.. exceptions.Select(part => part.ToImmutable())], [.. regions.Select(part => part.ToImmutable())]);
    }

    private static ImmutableArray<T>.Builder[] Parts<T>(int groups)
    {
        var parts = new ImmutableArray<T>.Builder[groups + 1];
        for (var part = 0; part < parts.Length; part++) parts[part] = ImmutableArray.CreateBuilder<T>();
        return parts;
    }
}
