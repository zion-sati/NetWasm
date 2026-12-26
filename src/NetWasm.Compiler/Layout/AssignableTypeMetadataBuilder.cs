// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Layout;

internal sealed class AssignableTypeMetadataBuilder(
    ITypeIdentityResolver identities,
    ITypeDefinitionResolver typeDefinitions,
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys,
    ManagedTypeLayouts types) : IAssignableTypeMetadataBuilder
{

    private readonly (CliTypeIdentity Type, int TypeId)[] _runtimeAssignableTypes =
        types.Objects
            .Select(pair =>
                (Type: identities.GetTypeIdentity(pair.Key), pair.Value.TypeId.Value))
            .Concat(types.ConstructedObjects.Select(pair =>
                (Type: pair.Key, pair.Value.TypeId.Value)))
            .Where(target => IsClosedRuntimeAssignableTarget(
                typeDefinitions,
                target.Type))
            .ToArray();

    // The runtime types filed by their relationship keys, built once for the first candidate. Candidates are built on
    // several threads at once; the index is only read once filed.
    private AssignableTargetIndex<(CliTypeIdentity Type, int TypeId)>? _targets;
    private object? _filing;

    public ImmutableArray<int> Build(CliTypeIdentity candidate)
    {
        if (candidate.Shape is CliTypeShape.ManagedByReference or
            CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer ||
            candidate.ContainsGenericParameters ||
            candidate.Shape == CliTypeShape.Named &&
            typeDefinitions.ResolveTypeIdentity(candidate).GenericArity != 0)
        {
            return [];
        }

        // A candidate classifies only the runtime types filed under the keys it reaches, each pair once. A shared
        // array's casting list holds only what every array of its shape converts to; the rest depends on its element.
        return [.. Targets(candidate)
            .Where(target => relationships.Classify(candidate, target.Type) is
                { IsAssignmentCompatible: true, RequiresElementCheck: false })
            .Select(target => target.TypeId)
            .Distinct()
            .Order()];
    }

    private List<(CliTypeIdentity Type, int TypeId)> Targets(CliTypeIdentity candidate) =>
        LazyInitializer.EnsureInitialized(ref _targets, ref _filing, FileTargets).Targets(candidate);

    private AssignableTargetIndex<(CliTypeIdentity Type, int TypeId)> FileTargets()
    {
        var targets = new AssignableTargetIndex<(CliTypeIdentity Type, int TypeId)>(relationshipKeys);
        foreach (var target in _runtimeAssignableTypes) targets.Add(target, target.Type);
        return targets;
    }

    private static bool IsClosedRuntimeAssignableTarget(
        ITypeDefinitionResolver typeDefinitions,
        CliTypeIdentity type)
    {
        if (type.ContainsGenericParameters)
        {
            return false;
        }

        if (type.Shape is CliTypeShape.SzArray or CliTypeShape.Array)
        {
            return true;
        }

        if (type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation))
        {
            return false;
        }

        var definition = typeDefinitions.ResolveTypeIdentity(type);
        return definition.IsInterface ||
               type.Shape == CliTypeShape.GenericInstantiation &&
               definition.GenericParameterVariances.Any(variance =>
                   variance != CliGenericVariance.Invariant);
    }
}
