// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.GarbageCollection;

public sealed class CalleeArgumentRootingClassifier(
    ITypeRepository types,
    IMethodRepository methods,
    IEntryLookup<string, DispatchCallSiteModel>? dispatchCallSites,
    IRuntimeAllocationSafepointClassifier runtimeSafepoints,
    ITypeClassifier typeClassifier,
    IMethodInitializationTriggerClassifier initializationTriggers,
    ITypeInitializerAllocationClassifier initializerAllocations) :
    ICalleeArgumentRootingClassifier
{
    private readonly ITypeRepository _types =
        types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods =
        methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IEntryLookup<string, DispatchCallSiteModel> _dispatchCallSites =
        dispatchCallSites ?? Lookups.NoEntries<string, DispatchCallSiteModel>();
    private readonly IRuntimeAllocationSafepointClassifier _runtimeSafepoints =
        runtimeSafepoints ?? throw new ArgumentNullException(nameof(runtimeSafepoints));
    private readonly ITypeClassifier _typeClassifier = typeClassifier ??
        throw new ArgumentNullException(nameof(typeClassifier));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));
    private readonly ITypeInitializerAllocationClassifier _initializerAllocations = initializerAllocations ??
        throw new ArgumentNullException(nameof(initializerAllocations));

    // A compiled callee roots each parameter it keeps live across its own
    // safepoints, as the single-cast delegate helper relies on, so a call need
    // not root the references it hands over. Arguments stay rooted where the
    // call site itself may collect first (a type initializer, an import's
    // marshalling, a runtime helper or a constrained receiver) or where the
    // callee is not a compiled body. A patch may add a target that differs, and does not
    // write the caller again, so an open site answers without its targets: CoreLib's shared
    // body is compiled, and for another call the caller roots.
    public int Classify(RootDecisionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var instruction = request.Instruction;
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
            IsConstrained(request))
        {
            return 0;
        }
        // A call names its callee by definition or by instantiation.
        var (declared, instance) = instruction.Operand is CilOperand.MethodInstance call
            ? (call.Value.Definition, (MethodInstanceModel?)call.Value)
            : (_methods.GetMethod(((CilOperand.Entity)instruction.Operand).Key), null);
        if (declared is { IsStatic: false, Name: "Invoke" } &&
            _typeClassifier.IsDelegateType(declared.DeclaringType) ||
            (instance is null
                ? _runtimeSafepoints.Classify(declared, _types)
                : _runtimeSafepoints.Classify(instance)))
        {
            return 0;
        }
        var dispatchKey = $"{request.Method.Method.CanonicalName}@{instruction.Offset:x8}";
        var calleeRoots = _dispatchCallSites.TryGetValue(dispatchKey, out var dispatch)
            ? dispatch.OpenReceivers
                ? dispatch.SharesObjectDispatch
                : dispatch.Targets.All(target => RootsItsArguments(target.Method.Definition, target.Method, request))
            : RootsItsArguments(declared, instance, request);
        return calleeRoots
            ? (instance?.Signature ?? declared.Signature).ArgumentCount(!declared.IsStatic)
            : 0;
    }

    // A runtime-async method's separate body is lowered CIL compiled as any body is, though it has no physical one.
    private bool RootsItsArguments(
        MethodDefinitionModel method,
        MethodInstanceModel? instance,
        RootDecisionRequest request) =>
        (method.HasBody || method.RuntimeAsyncBodyOf is not null) &&
        method is
        {
            UnsafeAccessor: null, IsDelegateAsynchronousCall: false,
            JSImport: null, NativeImport: null, WitImport: null
        } &&
        !(instance is null ? _runtimeSafepoints.Classify(method, _types) : _runtimeSafepoints.Classify(instance)) &&
        !(_initializationTriggers.Classify(method) &&
            _initializerAllocations.IsAllocating(method.DeclaringType, instance?.DeclaringType,
                request.AllocatingMethods, request.AllocatingConstructedMethods));

    // The block by its index (a graph numbers its blocks by position): a search of every block for each call made a
    // method with N calls cost N squared.
    private static bool IsConstrained(RootDecisionRequest request)
    {
        var instructions = request.Method.ControlFlow.Graph.GetBlock(request.Block).Instructions;
        var index = instructions.IndexOf(request.Instruction);
        return index > 0 && instructions[index - 1].Operation == CilOperation.Constrained;
    }
}
