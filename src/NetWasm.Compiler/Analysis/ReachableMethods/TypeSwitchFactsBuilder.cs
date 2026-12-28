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

internal sealed class TypeSwitchFactsBuilder : ITypeSwitchFactsBuilder
{
    public TypeSwitchFacts Build(
        CilMethodBody body,
        TypeSwitchPartition? partition,
        ReachabilityInstructionAnalysis instructions,
        GroupedExceptions grouped,
        RemovedConstructions removed)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(instructions);
        ArgumentNullException.ThrowIfNull(grouped);
        ArgumentNullException.ThrowIfNull(removed);
        return new(
            Unplaced(removed.Unguarded, removed.Guarded, partition),
            partition is null ? [] : Groups(partition, instructions, grouped, removed.Guarded),
            partition is null ? ImmutableDictionary<int, int>.Empty : Offsets(body, partition));
    }

    // The required types with those of guarded code whose type no comparison of the optimized body names, by that type's
    // name: the closure takes them in this order, and the dictionary's differs between two runs of the compiler.
    private static ImmutableArray<CliTypeIdentity> Unplaced(ImmutableArray<CliTypeIdentity> required,
        ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> guarded, TypeSwitchPartition? partition)
    {
        if (guarded.IsEmpty) return required;
        var compared = partition?.Groups.Select(group => group.Site.Type).ToHashSet() ?? [];
        return
        [
            .. required.Concat(guarded.Where(pair => !compared.Contains(pair.Key))
                .OrderBy(static pair => pair.Key.CanonicalName, StringComparer.Ordinal)
                .SelectMany(static pair => pair.Value)).Distinct(),
        ];
    }

    // Each comparison's group with its facts. A type only a comparison's guarded code constructed before optimization
    // goes with the first group that compares with that type; with none, it is required with the unguarded ones.
    private static ImmutableArray<TypeSwitchGroup> Groups(TypeSwitchPartition partition, ReachabilityInstructionAnalysis instructions,
        GroupedExceptions grouped, ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> required)
    {
        var groups = ImmutableArray.CreateBuilder<TypeSwitchGroup>(partition.Groups.Length);
        var placed = new HashSet<CliTypeIdentity>();
        for (var group = 0; group < partition.Groups.Length; group++)
        {
            var shape = partition.Groups[group];
            groups.Add(new(shape.Site, shape.Parent, instructions.Guarded[group], grouped.Requirements[group + 1],
                grouped.Regions[group + 1])
            {
                RequiredTypes = placed.Add(shape.Site.Type) && required.TryGetValue(shape.Site.Type, out var types) ? types : [],
            });
        }
        return groups.MoveToImmutable();
    }

    // The group of each instruction a comparison guards, by offset.
    private static ImmutableDictionary<int, int> Offsets(CilMethodBody body, TypeSwitchPartition partition)
    {
        var offsets = ImmutableDictionary.CreateBuilder<int, int>();
        for (var index = 0; index < body.Instructions.Length; index++)
        {
            if (partition.Instructions[index] > 0) offsets.Add(body.Instructions[index].Offset, partition.Instructions[index] - 1);
        }
        return offsets.ToImmutable();
    }
}
