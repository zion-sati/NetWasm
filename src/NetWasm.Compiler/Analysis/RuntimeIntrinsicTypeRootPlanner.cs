// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal sealed class RuntimeIntrinsicTypeRootPlanner(
    IRuntimeIntrinsicRegistry intrinsics,
    IIntrinsicDemandReader demands,
    IReadOnlyList<IIntrinsicRootContributor> contributors) : IRuntimeIntrinsicTypeRootPlanner
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IIntrinsicDemandReader _demands = demands ?? throw new ArgumentNullException(nameof(demands));
    private readonly IReadOnlyList<IIntrinsicRootContributor> _contributors = contributors ?? throw new ArgumentNullException(nameof(contributors));

    public RuntimeIntrinsicTypeRootPlan Plan(
        IEnumerable<MethodInstanceModel> reachableMethods,
        IEnumerable<CliTypeIdentity> reachableTypes,
        ImmutableArray<CliTypeIdentity> typeHandleSeeds = default,
        ImmutableArray<CliTypeIdentity> programAllocatedTypes = default)
    {
        ArgumentNullException.ThrowIfNull(reachableMethods);
        ArgumentNullException.ThrowIfNull(reachableTypes);
        var known = new RuntimeIntrinsicTypeRoots();
        Plan(reachableMethods, reachableTypes, typeHandleSeeds.IsDefault ? [] : typeHandleSeeds,
            programAllocatedTypes.IsDefault ? [] : programAllocatedTypes, known);
        var plan = known.Plan;
        return plan.RuntimeTypes.IsEmpty && plan.AllocatedTypes.IsEmpty && plan.InitializedTypes.IsEmpty &&
            plan.UninitializedObjectTypes.IsEmpty && !known.Demands.MarshalStructures
            ? RuntimeIntrinsicTypeRootPlan.Empty
            : plan;
    }

    // Plans what the closure's new methods and its types, handle seeds and allocated types add to the roots it has
    // planned so far, and returns what it has not planned before: everything, when the new methods changed the demands.
    public RuntimeIntrinsicTypeRootPlan Plan(
        IEnumerable<MethodInstanceModel> newMethods,
        IEnumerable<CliTypeIdentity> reachableTypes,
        IEnumerable<CliTypeIdentity> typeHandleSeeds,
        IEnumerable<CliTypeIdentity> programAllocatedTypes,
        RuntimeIntrinsicTypeRoots known)
    {
        ArgumentNullException.ThrowIfNull(newMethods);
        ArgumentNullException.ThrowIfNull(reachableTypes);
        ArgumentNullException.ThrowIfNull(typeHandleSeeds);
        ArgumentNullException.ThrowIfNull(programAllocatedTypes);
        ArgumentNullException.ThrowIfNull(known);
        var before = known.Demands;
        var enumValuesBefore = known.EnumValues.Count;
        foreach (var method in newMethods)
        {
            RuntimeIntrinsic? intrinsic = _intrinsics.TryGetIntrinsic(method.Definition.Key, out var found) ? found : null;
            known.Demands = _demands.Read(known.Demands, method, intrinsic);
            if (intrinsic == RuntimeIntrinsic.EnumGetValues) known.EnumValues.Add(method);
        }
        var types = Grow(known.Types, reachableTypes);
        var handles = Grow(known.Handles, typeHandleSeeds);
        var allocated = Grow(known.Allocated, programAllocatedTypes);
        if (!known.Planned || known.Demands != before)
        {
            // Demands that changed can change any type's part, so everything known is planned again and applied.
            known.Planned = true;
            known.RuntimeTypes.Clear();
            known.AllocatedTypes.Clear();
            known.InitializedTypes.Clear();
            known.UninitializedObjectTypes.Clear();
            known.StructMarshallingTypes.Clear();
            Contribute(new(known.Demands, [.. known.Types], [.. known.Handles], [.. known.Allocated], known.EnumValues), known);
            return known.Plan;
        }
        var grown = new RuntimeIntrinsicTypeRoots();
        Contribute(new(known.Demands, types, handles, allocated, [.. known.EnumValues.Skip(enumValuesBefore)]), grown);
        // Only what the known plan lacks, in canonical order.
        return new(New(grown.RuntimeTypes, known.RuntimeTypes), New(grown.AllocatedTypes, known.AllocatedTypes))
        {
            InitializedTypes = New(grown.InitializedTypes, known.InitializedTypes),
            UninitializedObjectTypes = New(grown.UninitializedObjectTypes, known.UninitializedObjectTypes),
            StructMarshallingTypes = New(grown.StructMarshallingTypes, known.StructMarshallingTypes),
            StructMarshallingFieldNames = known.Demands.StructMarshallingFieldNames,
            StructMarshallingConstructors = known.Demands.MarshalStructures && known.Demands.StructMarshallingConstruct,
        };

        static CliTypeIdentity[] Grow(HashSet<CliTypeIdentity> seen, IEnumerable<CliTypeIdentity> types)
        {
            var added = new List<CliTypeIdentity>();
            foreach (var type in types)
            {
                if (seen.Add(type)) added.Add(type);
            }
            return [.. added];
        }

        static ImmutableArray<CliTypeIdentity> New(
            HashSet<CliTypeIdentity> planned, HashSet<CliTypeIdentity> known) =>
            [.. planned.Where(known.Add).OrderBy(type => type.CanonicalName, StringComparer.Ordinal)];
    }

    private void Contribute(IntrinsicRootSources sources, RuntimeIntrinsicTypeRoots roots)
    {
        if (!sources.Demands.Any) return;
        foreach (var contributor in _contributors)
        {
            contributor.Contribute(sources, roots);
        }
    }
}
