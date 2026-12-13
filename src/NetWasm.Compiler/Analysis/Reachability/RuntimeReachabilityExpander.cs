// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability;

internal sealed class RuntimeReachabilityExpander(
    ISharedObjectDispatchResolver sharedObjectDispatch,
    IObjectDispatchSharing objectDispatchSharing,
    IDelegateTypeRecognizer delegateTypes,
    IRuntimeIntrinsicTypeRootPlanner runtimeIntrinsicTypeRoots,
    ISharedArrayTypeOfResolver sharedArrayTypeOf,
    ITypeDefinitionResolver typeDefinitions,
    ITypeIdentityResolver typeIdentities,
    IObjectArrayDelegateAdapterPlanner objectArrayDelegateAdapters,
    IAnalysisStepRecorder steps,
    bool verifies = false) : IRuntimeReachabilityExpander
{
    private readonly ISharedObjectDispatchResolver _sharedObjectDispatch = sharedObjectDispatch ??
        throw new ArgumentNullException(nameof(sharedObjectDispatch));
    private readonly IObjectDispatchSharing _objectDispatchSharing = objectDispatchSharing ??
        throw new ArgumentNullException(nameof(objectDispatchSharing));
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));
    private readonly IRuntimeIntrinsicTypeRootPlanner _runtimeIntrinsicTypeRoots = runtimeIntrinsicTypeRoots ??
        throw new ArgumentNullException(nameof(runtimeIntrinsicTypeRoots));
    private readonly ISharedArrayTypeOfResolver _sharedArrayTypeOf = sharedArrayTypeOf ??
        throw new ArgumentNullException(nameof(sharedArrayTypeOf));
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeIdentityResolver _typeIdentities = typeIdentities ??
        throw new ArgumentNullException(nameof(typeIdentities));
    private readonly IObjectArrayDelegateAdapterPlanner _objectArrayDelegateAdapters = objectArrayDelegateAdapters ??
        throw new ArgumentNullException(nameof(objectArrayDelegateAdapters));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public void Expand(ReachabilitySession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _steps.Record("shared object dispatch", () => AddSharedObjectDispatch(session));
        if (session.State.AllocatedTypes.Any(_delegateTypes.Recognize))
        {
            session.AddImplicit(ManagedExceptionKind.Argument, "System.ArgumentException");
            session.AddImplicit(ManagedExceptionKind.OutOfMemory, "System.OutOfMemoryException");
        }
        // The roots a closure has planned grow with it: each expansion plans what its new methods, types, handle seeds
        // and allocated types add, and applies only that, as applying a root again changes nothing.
        var known = session.IntrinsicTypeRoots ??= new RuntimeIntrinsicTypeRoots();
        var reached = session.State.MethodInstanceOrder;
        if (reached.Count != session.State.MethodInstances.Count)
        {
            throw new InvalidOperationException("The order of the methods reached has lost track of them.");
        }
        var newMethods = reached.GetRange(known.MethodsRead, reached.Count - known.MethodsRead);
        known.MethodsRead = reached.Count;
        var intrinsicRoots = _steps.Record("intrinsic type root plan", () => _runtimeIntrinsicTypeRoots.Plan(
            newMethods,
            ReachedTypes(session),
            session.TypeHandleSeeds,
            session.State.AllocatedTypes,
            known));
        if (verifies)
        {
            Verify(session, known.Plan);
        }
        _steps.Record("intrinsic type roots", () => AddIntrinsicRoots(session, intrinsicRoots, known.AllocatedTypes));
        _steps.Record("object array delegate adapters", () => AddObjectArrayDelegateAdapters(session));
    }

    private IEnumerable<CliTypeIdentity> ReachedTypes(ReachabilitySession session) =>
        session.State.Types.Select(_typeIdentities.GetTypeIdentity).Concat(session.State.ConstructedTypes);

    // The roots grown across the closure's expansions are the roots planned afresh from all it has reached.
    private void Verify(ReachabilitySession session, RuntimeIntrinsicTypeRootPlan grown)
    {
        var fresh = _runtimeIntrinsicTypeRoots.Plan(
            session.State.MethodInstances.Values,
            ReachedTypes(session),
            [.. session.TypeHandleSeeds],
            [.. session.State.AllocatedTypes]);
        if (!fresh.RuntimeTypes.SequenceEqual(grown.RuntimeTypes) ||
            !fresh.AllocatedTypes.SequenceEqual(grown.AllocatedTypes) ||
            !fresh.InitializedTypes.SequenceEqual(grown.InitializedTypes) ||
            !fresh.UninitializedObjectTypes.SequenceEqual(grown.UninitializedObjectTypes) ||
            !fresh.StructMarshallingTypes.SequenceEqual(grown.StructMarshallingTypes) ||
            fresh.StructMarshallingFieldNames != grown.StructMarshallingFieldNames ||
            fresh.StructMarshallingConstructors != grown.StructMarshallingConstructors)
        {
            throw new InvalidOperationException(
                "The intrinsic type roots grown across expansions differ from the roots planned afresh.");
        }
    }

    // Applies a plan's roots; the shared arrays follow every allocated type the closure's plans have given.
    private void AddIntrinsicRoots(
        ReachabilitySession session,
        RuntimeIntrinsicTypeRootPlan intrinsicRoots,
        IEnumerable<CliTypeIdentity> plannedAllocatedTypes)
    {
        foreach (var type in intrinsicRoots.RuntimeTypes)
        {
            session.AddRuntimeType(type);
            session.AddConstructedType(type);
        }
        foreach (var type in intrinsicRoots.InitializedTypes)
        {
            session.EnsureTypeInitialized(_typeDefinitions.ResolveTypeIdentity(type).Key, type);
        }
        // GetUninitializedObject allocates these without a constructor; delegates are
        // rejected before allocation.
        foreach (var type in intrinsicRoots.UninitializedObjectTypes.Where(type => !_delegateTypes.Recognize(type)))
        {
            session.AddRuntimeType(type);
            session.AddConstructedType(type);
            session.AddAllocatedType(type);
            session.State.UninitializedObjectTypes.Add(type);
        }
        session.State.StructMarshallingTypes.UnionWith(intrinsicRoots.StructMarshallingTypes);
        // Structure marshalling makes its structures' array fields from their element's Type.
        foreach (var type in intrinsicRoots.StructMarshallingTypes) session.State.TypeSwitches.See(type);
        session.State.StructMarshallingFieldNames |= intrinsicRoots.StructMarshallingFieldNames;
        if (intrinsicRoots.StructMarshallingConstructors)
        {
            foreach (var type in intrinsicRoots.StructMarshallingTypes)
            {
                session.AddStructureConstructor(type);
            }
        }
        foreach (var type in intrinsicRoots.AllocatedTypes)
        {
            session.AddAllocatedType(type);
        }
        // GetType of an object of a shared array type answers its element's array type, which CoreLib finds.
        var shared = plannedAllocatedTypes.Where(SharedArrayShapes.IsShared).ToArray();
        if (shared.Length != 0 && (session.State.SharedArrays is null || shared.Length != session.State.SharedArrays.Types.Length))
        {
            // The same CoreLib method each time the shared arrays grow.
            var typeOf = _sharedArrayTypeOf.Resolve();
            session.State.SharedArrays = new([.. shared.OrderBy(type => type.CanonicalName, StringComparer.Ordinal)], typeOf);
            session.VisitGenerated(CilOperation.Call, typeOf);
        }
    }

    // A factory's adapter depends only on the factory, and an adapter added stays, so each expansion plans the
    // adapters of the methods reached since the last.
    private void AddObjectArrayDelegateAdapters(ReachabilitySession session)
    {
        var reached = session.State.MethodInstanceOrder;
        var newMethods = reached.GetRange(session.AdapterMethodsRead, reached.Count - session.AdapterMethodsRead);
        session.AdapterMethodsRead = reached.Count;
        foreach (var pair in _objectArrayDelegateAdapters.Plan(newMethods))
        {
            if (!session.State.ObjectArrayDelegateAdapters.TryAdd(pair.Key, pair.Value))
            {
                continue;
            }
            var plan = pair.Value;
            session.EnqueueGenerated(plan.Target);
            if (plan.IsSupported)
            {
                session.AddAllocatedType(plan.DelegateType);
                session.AddConstructedType(plan.DelegateType);
                session.AddCallable(plan.Target);
            }
        }
        if (verifies && !_objectArrayDelegateAdapters.Plan(session.State.MethodInstances.Values).Keys
                .All(session.State.ObjectArrayDelegateAdapters.ContainsKey))
        {
            throw new InvalidOperationException(
                "The object array delegate adapters planned by delta lack one planned afresh.");
        }
    }

    // A virtual call on object with as many targets as the preset shares at calls CoreLib's shared body for it,
    // which is reached here.
    private void AddSharedObjectDispatch(ReachabilitySession session)
    {
        var demanded = session.State.DispatchDeclarations
            .Where(pair => pair.Value.Operation == CilOperation.CallVirtual &&
                pair.Value.ReceiverBound is null &&
                !session.State.SharedObjectDispatch.ContainsKey(pair.Value.Declaration.CanonicalName) &&
                // An unbounded site reaches every target of its slot use.
                session.State.DispatchTargets.TryGetValue(
                    new DispatchSlot(pair.Value.Operation, pair.Value.Declaration.CanonicalName),
                    out var siteTargets) &&
                _objectDispatchSharing.Shares(siteTargets.Count))
            .Select(pair => pair.Value.Declaration)
            .DistinctBy(declaration => declaration.CanonicalName)
            .ToArray();
        foreach (var declaration in demanded)
        {
            if (_sharedObjectDispatch.Resolve(declaration) is { } helper)
            {
                session.State.SharedObjectDispatch.Add(declaration.CanonicalName, helper);
                session.VisitGenerated(CilOperation.Call, helper);
            }
        }
    }
}
