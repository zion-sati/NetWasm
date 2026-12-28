// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability;

internal interface IReachabilityInstructionApplier
{
    // Adds what a body's instructions reach to the closure: types, strings, members, dispatched calls and callables.
    void Apply(ReachabilitySession session, ReachabilityInstructionAnalysis analysis);
}

internal sealed class ReachabilityInstructionApplier(
    ITypeIdentityResolver typeIdentities,
    IStructComparisonReacher structComparisons) : IReachabilityInstructionApplier
{
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ??
        throw new ArgumentNullException(nameof(typeIdentities));
    private readonly IStructComparisonReacher _structComparisons = structComparisons ??
        throw new ArgumentNullException(nameof(structComparisons));

    public void Apply(ReachabilitySession session, ReachabilityInstructionAnalysis analysis)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(analysis);
        session.TypeHandleSeeds.UnionWith(analysis.RuntimeTypes);
        session.State.RequiresTypeFacts |= analysis.RequiresTypeFacts;
        session.State.RequiresGenericArguments |= analysis.RequiresGenericArguments;
        session.State.RequiresDeclaringTypes |= analysis.RequiresDeclaringTypes;
        session.State.RequiresGenericDefinitions |= analysis.RequiresGenericDefinitions;
        session.State.RequiresAssemblies |= analysis.RequiresAssemblies;
        session.State.RequiresElementTypes |= analysis.RequiresElementTypes;
        session.State.RequiresNullableUnderlyingTypes |= analysis.RequiresNullableUnderlyingTypes;
        session.State.RequiresTypeAttributes |= analysis.RequiresTypeAttributes;
        session.State.RequiresInterfaces |= analysis.RequiresInterfaces;
        session.State.RequiresMemberNames |= analysis.RequiresMemberNames;
        session.State.RequiresManifestResources |= analysis.RequiresManifestResources;
        session.State.RequiresAssemblyNames |= analysis.RequiresAssemblyNames;
        session.State.RequiresAssemblyEnumeration |= analysis.RequiresAssemblyEnumeration;
        if (analysis.LooksUpUnknownDefinition) session.State.TypeSwitches.Scan();
        foreach (var definition in analysis.LookedUpDefinitions) session.State.TypeSwitches.LookUp(definition);
        foreach (var type in analysis.RuntimeTypes)
        {
            session.AddRuntimeType(type);
        }
        foreach (var type in analysis.TypeObjects)
        {
            session.AddTypeObject(type);
        }
        foreach (var type in analysis.ConstructedTypes)
        {
            session.AddConstructedType(type, retainElementModifierIdentity: true);
        }
        foreach (var type in analysis.AllocatedTypes)
        {
            session.AddAllocatedType(type);
        }
        foreach (var type in analysis.Types)
        {
            session.State.Types.Add(type);
            session.State.TypeDependencyPaths.TryAdd(_typeIdentities.GetTypeIdentity(type).CanonicalName,
                session.CurrentDependencyPath);
        }
        foreach (var literal in analysis.Strings)
        {
            session.State.Strings.Add(literal);
        }
        foreach (var method in analysis.Methods)
        {
            session.VisitMethod(method.Operation, method.Method);
        }
        foreach (var entity in analysis.Entities)
        {
            session.VisitEntity(entity.Operation, entity.Entity);
        }
        foreach (var field in analysis.Fields)
        {
            session.VisitField(field);
        }
        foreach (var method in analysis.MethodDescriptors)
        {
            session.AddMethodDescriptor(method);
        }
        foreach (var field in analysis.FieldDescriptors)
        {
            session.AddFieldDescriptor(field);
        }
        foreach (var dispatch in analysis.Dispatches)
        {
            session.AddDispatch(dispatch.Key, dispatch.Declaration);
        }
        foreach (var site in analysis.CallSites)
        {
            if (site.ConstrainedType is { IsValueType: true } receiver)
                _structComparisons.Reach(session, site.Target, receiver);
        }
        foreach (var callable in analysis.CallableMethods)
        {
            session.AddCallable(callable);
        }
        foreach (var callback in analysis.NativeCallbacks)
        {
            session.State.NativeCallbacks.TryAdd(callback.CanonicalName, callback);
        }
    }
}
