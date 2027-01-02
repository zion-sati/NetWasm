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
    ICollectionReturnPathAnalyzer returnPaths,
    IUnconditionalSafepointClassifier unconditional) : IAllocationCapabilityAnalyzer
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
    private readonly IUnconditionalSafepointClassifier _unconditional = unconditional ??
        throw new ArgumentNullException(nameof(unconditional));

    public AllocationCapabilities Analyze(AllocationCapabilityAnalysisRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Methods);
        ArgumentNullException.ThrowIfNull(request.ConstructedMethods);
        ArgumentNullException.ThrowIfNull(request.DispatchCallSites);

        var directIdentities = request.Methods.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Method.CanonicalName);
        KeyValuePair<string, ManagedMethodBody>[] bodies =
        [
            .. request.Methods.Select(pair => KeyValuePair.Create(directIdentities[pair.Key], pair.Value)),
            .. request.ConstructedMethods,
        ];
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
        // Intrinsic bodies are left out. The others' return paths, and whether they collect by themselves, are found
        // on all cores: one at a time this took 2 s of the issue-253 SampleApp's program builds on the i7.
        var classified = OrderedParallel.Map(bodies.Length, index => Classify(bodies[index].Value));
        var analyzed = new List<KeyValuePair<string, ManagedMethodBody>>(bodies.Length);
        var pathsOf = new Dictionary<string, CollectionReturnPaths>(bodies.Length, StringComparer.Ordinal);
        var returning = new HashSet<string>(StringComparer.Ordinal);
        var allocating = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < bodies.Length; index++)
        {
            if (classified[index] is not { } own) continue;
            var identity = bodies[index].Key;
            analyzed.Add(bodies[index]);
            pathsOf.Add(identity, own.Paths);
            if (own.Returns) returning.Add(identity);
            if (own.Returns || own.Allocates) allocating.Add(identity);
        }

        // A method allocates when it calls one that does: the least fixed point from the directly allocating methods.
        var calls = new CallSites(
            directIdentities, directInitializers, constructedInitializers, request.DispatchCallSites);
        Close(allocating,
            [.. analyzed.Where(pair => !allocating.Contains(pair.Key))],
            static (_, _) => true, calls);

        // A method also returns after collecting when it can return after a call that may: the least fixed point, as
        // above, over the methods that may collect at all. A call whose callee collects only on its way to throwing is
        // not such a point; where a handler here catches what it throws, the raise above already counts.
        Close(returning,
            [.. analyzed.Where(pair => allocating.Contains(pair.Key) && !returning.Contains(pair.Key))],
            (identity, instruction) => pathsOf[identity].ReturningOffsets.Contains(instruction.Offset), calls);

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

    // A method's own part: none for an intrinsic. A method returns after collecting by itself when it can return after
    // a point that collects: a type initializer (whose cached-failure dispatch can run allocating exception filters
    // even when its managed body allocates nothing), an allocation that can be followed by a return, or a raise (whose
    // exception the runtime allocates) caught by a handler that returns. It allocates by itself when it does that or
    // has any point that collects.
    private OwnCapabilities? Classify(ManagedMethodBody method)
    {
        if (_intrinsics.TryGetIntrinsic(method.Method.Definition.Key, out _)) return null;
        var paths = _returnPaths.Analyze(method);
        var returns = method.Method.Definition.Name == ".cctor" || paths.ReturnsAfterRaising;
        var allocates = false;
        foreach (var instruction in Instructions(method))
        {
            if (!_unconditional.RequiresRootDecision(instruction)) continue;
            allocates = true;
            if (paths.ReturningOffsets.Contains(instruction.Offset))
            {
                returns = true;
                break;
            }
        }
        return new(paths, returns, allocates);
    }

    private sealed record OwnCapabilities(CollectionReturnPaths Paths, bool Returns, bool Allocates);

    // The least fixed point of the set over the candidates: a candidate joins it when one of the instructions the
    // filter passes calls a member (CallsAllocatingMethod). Each candidate is checked against the set as it stood, on
    // all cores, noting the methods whose membership it found missing; then each method that joins brings in the
    // candidates that noted it. The property is monotone, so this reaches the set checking them one by one would.
    // Checking every undecided candidate again after each round of additions rescanned the methods that never join
    // once per level of the call graph.
    private void Close(
        HashSet<string> set,
        KeyValuePair<string, ManagedMethodBody>[] candidates,
        Func<string, CilInstruction, bool> considered,
        CallSites calls)
    {
        var checkedOnce = OrderedParallel.Map(candidates.Length, index =>
        {
            var (identity, body) = (candidates[index].Key, candidates[index].Value);
            var missing = new List<string>();
            foreach (var instruction in Instructions(body))
            {
                if (considered(identity, instruction) &&
                    CallsAllocatingMethod(identity, body, instruction, set, calls, missing))
                    return null;
            }
            return missing;
        });
        var waiting = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        var joined = new Queue<string>();
        for (var index = 0; index < candidates.Length; index++)
        {
            if (checkedOnce[index] is not { } missing)
            {
                joined.Enqueue(candidates[index].Key);
                continue;
            }
            foreach (var member in missing)
            {
                if (!waiting.TryGetValue(member, out var candidatesWaiting))
                    waiting.Add(member, candidatesWaiting = []);
                candidatesWaiting.Add(index);
            }
        }
        foreach (var member in joined) set.Add(member);
        while (joined.TryDequeue(out var member))
        {
            if (!waiting.Remove(member, out var candidatesWaiting)) continue;
            foreach (var index in candidatesWaiting)
            {
                if (set.Add(candidates[index].Key)) joined.Enqueue(candidates[index].Key);
            }
        }
    }

    // Whether the method is in the set; one that is not is noted as missing.
    private static bool Holds(HashSet<string> set, string method, List<string> missing)
    {
        if (set.Contains(method)) return true;
        missing.Add(method);
        return false;
    }

    // Where a call or a static field access finds the method it may run.
    private sealed record CallSites(
        Dictionary<EntityKey, string> DirectIdentities,
        Dictionary<EntityKey, string> DirectInitializers,
        Dictionary<string, string> ConstructedInitializers,
        IReadOnlyDictionary<string, DispatchCallSiteModel> DispatchCallSites);

    // Whether the instruction may run a method in the set (or collects whatever the set holds). Every method it finds
    // missing from the set on the way is noted, so when it answers no it has noted every method whose joining would
    // make it answer yes.
    private bool CallsAllocatingMethod(
        string caller,
        ManagedMethodBody callerMethod,
        CilInstruction instruction,
        HashSet<string> allocating,
        CallSites calls,
        List<string> missing)
    {
        var (directIdentities, directInitializers, constructedInitializers, dispatchCallSites) =
            (calls.DirectIdentities, calls.DirectInitializers, calls.ConstructedInitializers, calls.DispatchCallSites);
        if (instruction.Operation is CilOperation.LoadStaticField or
            CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
        {
            // An access with no initialization check cannot run the initializer.
            if (_initializedFields.IsInitializedFor(
                    callerMethod.Method.Definition,
                    callerMethod.Method.DeclaringType,
                    callerMethod.Body.Instructions,
                    callerMethod.Body.ArrayBoundsProof,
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
            return initializer is not null && Holds(allocating, initializer, missing);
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
            // A type a patch adds may bring a method that collects.
            if (dispatch.OpenReceivers) return true;
            foreach (var dispatched in dispatch.Targets)
            {
                if (HasAllocatingInitializer(dispatched.Method.Definition, dispatched.Method.DeclaringType,
                        allocating, directInitializers, constructedInitializers, missing) ||
                    _runtimeSafepoints.Classify(dispatched.Method) ||
                    Holds(allocating, dispatched.Method.CanonicalName, missing))
                    return true;
            }
            return false;
        }
        if (instruction.Operand is CilOperand.Entity target)
        {
            var directMethod = _methods.GetMethod(target.Key);
            return HasAllocatingInitializer(directMethod, null, allocating,
                       directInitializers, constructedInitializers, missing) ||
                   directMethod.JSImport is not null ||
                   directMethod.NativeImport is not null ||
                   directIdentities.TryGetValue(target.Key, out var identity) &&
                   Holds(allocating, identity, missing);
        }

        var method = ((CilOperand.MethodInstance)instruction.Operand).Value;
        return HasAllocatingInitializer(method.Definition, method.DeclaringType, allocating,
                   directInitializers, constructedInitializers, missing) ||
               method.Definition.JSImport is not null ||
               method.Definition.NativeImport is not null ||
               Holds(allocating, method.CanonicalName, missing);
    }

    private bool HasAllocatingInitializer(
        MethodDefinitionModel method,
        CliTypeIdentity? declaringType,
        HashSet<string> allocating,
        Dictionary<EntityKey, string> directInitializers,
        Dictionary<string, string> constructedInitializers,
        List<string> missing)
    {
        if (!_initializationTriggers.Classify(method))
            return false;
        var initializer = declaringType is { Shape: CliTypeShape.GenericInstantiation }
            ? constructedInitializers.GetValueOrDefault(declaringType.CanonicalName)
            : directInitializers.GetValueOrDefault(method.DeclaringType);
        return initializer is not null && Holds(allocating, initializer, missing);
    }
}
