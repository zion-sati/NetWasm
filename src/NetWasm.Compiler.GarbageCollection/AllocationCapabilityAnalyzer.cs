// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class AllocationCapabilityAnalyzer(
    ITypeRepository types,
    IFieldRepository fields,
    IMethodRepository methods,
    IRuntimeAllocationSafepointClassifier runtimeSafepoints,
    IRuntimeIntrinsicRegistry intrinsics,
    ITypeClassifier typeClassifier,
    IMethodInitializationTriggerClassifier initializationTriggers,
    IStaticFieldInitializationClassifier initializedFields,
    ICollectionReturnPathAnalyzer returnPaths) : IAllocationCapabilityAnalyzer
{
    private readonly ITypeRepository _types =
        types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields =
        fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IRuntimeAllocationSafepointClassifier _runtimeSafepoints =
        runtimeSafepoints ?? throw new ArgumentNullException(nameof(runtimeSafepoints));
    private readonly IRuntimeIntrinsicRegistry _intrinsics =
        intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    private readonly ITypeClassifier _typeClassifier = typeClassifier ??
        throw new ArgumentNullException(nameof(typeClassifier));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly IStaticFieldInitializationClassifier _initializedFields = initializedFields ??
        throw new ArgumentNullException(nameof(initializedFields));
    private readonly ICollectionReturnPathAnalyzer _returnPaths = returnPaths ??
        throw new ArgumentNullException(nameof(returnPaths));

    public AllocationCapabilities Analyze(AllocationCapabilityAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Methods);
        ArgumentNullException.ThrowIfNull(request.ConstructedMethods);
        ArgumentNullException.ThrowIfNull(request.DispatchCallSites);

        var directIdentities = request.Methods.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Method.CanonicalName);
        var bodies = request.Methods
            .Select(pair => (Identity: directIdentities[pair.Key], pair.Value))
            .Concat(request.ConstructedMethods.Select(pair =>
                (Identity: pair.Key, pair.Value)))
            .ToDictionary(
                pair => pair.Identity,
                pair => pair.Value,
                StringComparer.Ordinal);
        var directInitializers = request.Methods
            .Where(pair => pair.Value.Method.Definition.Name == ".cctor")
            .ToDictionary(
                pair => pair.Value.Method.Definition.DeclaringType,
                pair => directIdentities[pair.Key]);
        var constructedInitializers = request.ConstructedMethods
            .Where(pair => pair.Value.Method.Definition.Name == ".cctor")
            .ToDictionary(
                pair => pair.Value.Method.DeclaringType.CanonicalName,
                pair => pair.Key,
                StringComparer.Ordinal);
        var intrinsicBodies = bodies
            .Where(pair => _intrinsics.TryGetIntrinsic(
                pair.Value.Method.Definition.Key,
                out _))
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.Ordinal);
        var analyzed = bodies.Where(pair => !intrinsicBodies.Contains(pair.Key)).ToArray();
        var paths = OrderedParallel.Map(analyzed.Length, index => _returnPaths.Analyze(analyzed[index].Value));
        var pathsOf = new Dictionary<string, CollectionReturnPaths>(analyzed.Length, StringComparer.Ordinal);
        for (var index = 0; index < analyzed.Length; index++) pathsOf.Add(analyzed[index].Key, paths[index]);
        // A method returns after collecting when it can return after a point that collects: a type initializer (whose
        // cached-failure dispatch can run allocating exception filters even when its managed body allocates nothing),
        // an allocation that can be followed by a return, or a raise (whose exception the runtime allocates) caught by
        // a handler that returns.
        var returning = analyzed
            .Where(pair => pair.Value.Method.Definition.Name == ".cctor" ||
                pathsOf[pair.Key].ReturnsAfterRaising ||
                Instructions(pair.Value).Any(instruction =>
                    CilSafepointClassifier.RequiresUnconditionalRootDecision(instruction) &&
                    pathsOf[pair.Key].ReturningOffsets.Contains(instruction.Offset)))
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.Ordinal);
        var allocating = analyzed
            .Where(pair => returning.Contains(pair.Key) ||
                Instructions(pair.Value).Any(instruction =>
                    CilSafepointClassifier.RequiresUnconditionalRootDecision(instruction)))
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.Ordinal);

        // A method allocates when it calls one that does: the least fixed point from the
        // directly allocating methods. Each pass checks every method still undecided against
        // the set as it stood, on all cores, then adds the ones found; the property is
        // monotone, so this reaches the same set as checking them one by one.
        var pending = bodies
            .Where(pair => !allocating.Contains(pair.Key) && !intrinsicBodies.Contains(pair.Key))
            .ToArray();
        while (pending.Length != 0)
        {
            var current = pending;
            var found = OrderedParallel.Map(current.Length, index => Instructions(current[index].Value).Any(instruction =>
                CallsAllocatingMethod(
                    current[index].Key,
                    current[index].Value,
                    instruction,
                    allocating,
                    directIdentities,
                    directInitializers,
                    constructedInitializers,
                    request.DispatchCallSites)));
            var remaining = new List<KeyValuePair<string, ManagedMethodBody>>(current.Length);
            for (var index = 0; index < current.Length; index++)
            {
                if (found[index]) allocating.Add(current[index].Key);
                else remaining.Add(current[index]);
            }
            if (remaining.Count == current.Length) break;
            pending = [.. remaining];
        }

        // A method also returns after collecting when it can return after a call that may: the least fixed point, as
        // above, over the methods that may collect at all. A call whose callee collects only on its way to throwing is
        // not such a point; where a handler here catches what it throws, the raise above already counts.
        var undecided = analyzed
            .Where(pair => allocating.Contains(pair.Key) && !returning.Contains(pair.Key))
            .ToArray();
        while (undecided.Length != 0)
        {
            var current = undecided;
            var found = OrderedParallel.Map(current.Length, index => Instructions(current[index].Value).Any(instruction =>
                pathsOf[current[index].Key].ReturningOffsets.Contains(instruction.Offset) &&
                CallsAllocatingMethod(
                    current[index].Key,
                    current[index].Value,
                    instruction,
                    returning,
                    directIdentities,
                    directInitializers,
                    constructedInitializers,
                    request.DispatchCallSites)));
            var remaining = new List<KeyValuePair<string, ManagedMethodBody>>(current.Length);
            for (var index = 0; index < current.Length; index++)
            {
                if (found[index]) returning.Add(current[index].Key);
                else remaining.Add(current[index]);
            }
            if (remaining.Count == current.Length) break;
            undecided = [.. remaining];
        }

        return new AllocationCapabilities(
            [..
                request.Methods
                    .Where(pair => allocating.Contains(directIdentities[pair.Key]))
                    .Select(pair => pair.Key)],
            request.ConstructedMethods.Keys
                .Where(allocating.Contains)
                .ToImmutableHashSet(StringComparer.Ordinal))
        {
            ReturnsAfterCollecting =
            [..
                request.Methods
                    .Where(pair => returning.Contains(directIdentities[pair.Key]))
                    .Select(pair => pair.Key)],
            ConstructedReturnsAfterCollecting = request.ConstructedMethods.Keys
                .Where(returning.Contains)
                .ToImmutableHashSet(StringComparer.Ordinal),
        };
    }

    private static ImmutableArray<CilInstruction> Instructions(ManagedMethodBody method) =>
        method.Body.Instructions;

    private bool CallsAllocatingMethod(
        string caller,
        ManagedMethodBody callerMethod,
        CilInstruction instruction,
        HashSet<string> allocating,
        Dictionary<EntityKey, string> directIdentities,
        Dictionary<EntityKey, string> directInitializers,
        Dictionary<string, string> constructedInitializers,
        IReadOnlyDictionary<string, DispatchCallSiteModel> dispatchCallSites)
    {
        if (instruction.Operation is CilOperation.LoadStaticField or
            CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
        {
            // An access with no initialization check cannot run the initializer.
            if (_initializedFields.IsInitializedFor(
                    callerMethod.Method.Definition,
                    callerMethod.Method.DeclaringType,
                    callerMethod.Body.Instructions,
                    instruction))
            {
                return false;
            }
            string? initializer;
            if (instruction.Operand is CilOperand.FieldInstance field)
            {
                if (constructedInitializers.TryGetValue(
                        field.Value.DeclaringType.CanonicalName,
                        out var constructed))
                {
                    initializer = constructed;
                }
                else if (directInitializers.TryGetValue(
                             field.Value.Definition.DeclaringType,
                             out var direct))
                {
                    initializer = direct;
                }
                else
                {
                    initializer = null;
                }
            }
            else
            {
                var fieldDefinition = _fields.GetField(
                    ((CilOperand.Entity)instruction.Operand).Key);
                initializer = directInitializers.TryGetValue(
                    fieldDefinition.DeclaringType,
                    out var entityDirect)
                    ? entityDirect
                    : null;
            }
            return initializer is not null && allocating.Contains(initializer);
        }
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual))
        {
            return false;
        }
        var calledMethod = instruction.Operand is CilOperand.Entity entityCall
            ? _methods.GetMethod(entityCall.Key)
            : ((CilOperand.MethodInstance)instruction.Operand).Value.Definition;
        // The generated delegate helper can collect even though Invoke has no
        // managed body and is not represented by ordinary virtual dispatch.
        if (calledMethod is { IsStatic: false, Name: "Invoke" } &&
            _typeClassifier.IsDelegateType(calledMethod.DeclaringType))
        {
            return true;
        }
        // Emission can replace a declared intrinsic before virtual dispatch.
        // Its hidden allocations remain safepoints even with no managed body.
        if (instruction.Operand is CilOperand.Entity
            ? _runtimeSafepoints.Classify(calledMethod, _types)
            : _runtimeSafepoints.Classify(((CilOperand.MethodInstance)instruction.Operand).Value))
        {
            return true;
        }
        var dispatchKey = $"{caller}@{instruction.Offset:x8}";
        if (dispatchCallSites.TryGetValue(dispatchKey, out var dispatch))
        {
            return dispatch.Targets.Any(target =>
                HasAllocatingInitializer(target.Method.Definition, target.Method.DeclaringType,
                    allocating, directInitializers, constructedInitializers) ||
                _runtimeSafepoints.Classify(target.Method) ||
                allocating.Contains(target.Method.CanonicalName));
        }
        if (instruction.Operand is CilOperand.Entity target)
        {
            var directMethod = _methods.GetMethod(target.Key);
            return HasAllocatingInitializer(directMethod, null, allocating,
                       directInitializers, constructedInitializers) ||
                   directMethod.JSImport is not null ||
                   directMethod.NativeImport is not null ||
                   directIdentities.TryGetValue(target.Key, out var identity) &&
                   allocating.Contains(identity);
        }

        var method = ((CilOperand.MethodInstance)instruction.Operand).Value;
        return HasAllocatingInitializer(method.Definition, method.DeclaringType, allocating,
                   directInitializers, constructedInitializers) ||
               method.Definition.JSImport is not null ||
               method.Definition.NativeImport is not null ||
               allocating.Contains(method.CanonicalName);
    }

    private bool HasAllocatingInitializer(
        MethodDefinitionModel method,
        CliTypeIdentity? declaringType,
        HashSet<string> allocating,
        Dictionary<EntityKey, string> directInitializers,
        Dictionary<string, string> constructedInitializers)
    {
        if (!_initializationTriggers.Classify(method))
            return false;
        var initializer = declaringType is { Shape: CliTypeShape.GenericInstantiation }
            ? constructedInitializers.GetValueOrDefault(declaringType.CanonicalName)
            : directInitializers.GetValueOrDefault(method.DeclaringType);
        return initializer is not null && allocating.Contains(initializer);
    }
}
