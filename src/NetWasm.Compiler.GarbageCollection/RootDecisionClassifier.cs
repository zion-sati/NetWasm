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

public sealed class RootDecisionClassifier(
    ITypeRepository types,
    IFieldRepository fields,
    IMethodRepository methods,
    IEntryLookup<string, DispatchCallSiteModel>? dispatchCallSites,
    IRuntimeAllocationSafepointClassifier runtimeSafepoints,
    ITypeClassifier typeClassifier,
    IMethodInitializationTriggerClassifier initializationTriggers,
    IStaticFieldInitializationClassifier initializedFields,
    ITypeInitializerAllocationClassifier initializerAllocations,
    IUnconditionalSafepointClassifier unconditional,
    IExceptionalTransferClassifier transfers) :
    IRootDecisionClassifier
{
    private readonly ITypeRepository _types =
        types ?? throw new ArgumentNullException(nameof(types));
    private readonly IFieldRepository _fields =
        fields ?? throw new ArgumentNullException(nameof(fields));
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
    private readonly IStaticFieldInitializationClassifier _initializedFields = initializedFields ??
        throw new ArgumentNullException(nameof(initializedFields));
    private readonly ITypeInitializerAllocationClassifier _initializerAllocations = initializerAllocations ??
        throw new ArgumentNullException(nameof(initializerAllocations));
    private readonly IUnconditionalSafepointClassifier _unconditional = unconditional ??
        throw new ArgumentNullException(nameof(unconditional));
    private readonly IExceptionalTransferClassifier _transfers = transfers ??
        throw new ArgumentNullException(nameof(transfers));

    public bool Decide(RootDecisionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Method);
        ArgumentNullException.ThrowIfNull(request.Instruction);
        ArgumentNullException.ThrowIfNull(request.AllocatingMethods);
        ArgumentNullException.ThrowIfNull(request.AllocatingConstructedMethods);
        var instruction = request.Instruction;
        if (_unconditional.RequiresRootDecision(instruction))
        {
            return true;
        }
        var protectedBlock = !request.IgnoresHandlers &&
            !request.Method.ControlFlow.Graph.ExceptionalSuccessors[request.Block].IsEmpty;
        // A static field access throws only from the type initializer it may run, which it runs only where it has an
        // initialization check (StaticInitializerGuardResolver plans no other): in a protected block such an access is
        // a decision point, as what it throws may reach a handler here, and elsewhere where the initializer may
        // collect. One without a check neither throws nor collects. A runtime-async method's body is one protected
        // block, so its accesses of the result slot and the direct-call request published and cleared roots around
        // stores that can do neither.
        if (instruction.Operation is CilOperation.LoadStaticField or
            CilOperation.LoadStaticFieldAddress or CilOperation.StoreStaticField)
        {
            return MayRunTypeInitializer(request.Method, instruction) &&
                (protectedBlock || IsAllocatingStaticInitialization(
                    instruction,
                    request.AllocatingMethods,
                    request.AllocatingConstructedMethods));
        }
        if (_transfers.MayTransfer(instruction) && protectedBlock)
        {
            return true;
        }
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual))
            return false;
        var calledMethod = instruction.Operand switch
        {
            CilOperand.Entity entityCall => _methods.GetMethod(entityCall.Key),
            CilOperand.MethodInstance instanceCall => instanceCall.Value.Definition,
            _ => null,
        };
        // Delegate helpers may invoke any reachable target, including one that
        // collects. Their declaration has no managed body or ordinary dispatch
        // target whose allocation capability can establish this boundary.
        if (calledMethod is { IsStatic: false, Name: "Invoke" } &&
            _typeClassifier.IsDelegateType(calledMethod.DeclaringType))
        {
            return true;
        }
        // Keep the publication boundary aligned with intrinsic-first emission
        // and allocation propagation, including bodyless dispatch targets.
        var runtimeSafepoint = instruction.Operand switch
        {
            CilOperand.Entity => _runtimeSafepoints.Classify(calledMethod!, _types),
            CilOperand.MethodInstance instance => _runtimeSafepoints.Classify(instance.Value),
            _ => false,
        };
        if (runtimeSafepoint)
            return true;
        var caller = request.Method.Method.CanonicalName;
        var dispatchKey = $"{caller}@{instruction.Offset:x8}";
        if (_dispatchCallSites.TryGetValue(dispatchKey, out var dispatch))
        {
            // A type a patch adds may bring a method that collects.
            return dispatch.OpenReceivers || dispatch.Targets.Any(target =>
                IsAllocatingMethodInitialization(target.Method.Definition, target.Method.DeclaringType, request) ||
                _runtimeSafepoints.Classify(target.Method) ||
                (target.Method.IsConstructed
                    ? request.AllocatingConstructedMethods.Contains(target.Method.CanonicalName)
                    : request.AllocatingMethods.Contains(target.Method.Definition.Key)));
        }
        return instruction.Operand switch
        {
            CilOperand.Entity target =>
                IsAllocatingMethodInitialization(_methods.GetMethod(target.Key), null, request) ||
                _methods.GetMethod(target.Key).JSImport is not null ||
                _methods.GetMethod(target.Key).NativeImport is not null ||
                request.AllocatingMethods.Contains(target.Key) &&
                _methods.GetMethod(target.Key).HasManagedBody,
            CilOperand.MethodInstance target =>
                IsAllocatingMethodInitialization(target.Value.Definition, target.Value.DeclaringType, request) ||
                target.Value.Definition.JSImport is not null ||
                target.Value.Definition.NativeImport is not null ||
                (target.Value.IsConstructed
                    ? request.AllocatingConstructedMethods.Contains(target.Value.CanonicalName)
                    : request.AllocatingMethods.Contains(target.Value.Definition.Key)) &&
                target.Value.Definition.HasManagedBody,
            _ => false,
        };
    }

    // Whether the access has an initialization check: its field's type has an initializer this access may be the first
    // to run.
    private bool MayRunTypeInitializer(ManagedMethodBody accessor, CilInstruction instruction)
    {
        var field = instruction.Operand switch
        {
            CilOperand.FieldInstance instance => instance.Value.Definition,
            CilOperand.Entity entity => _fields.GetField(entity.Key),
            _ => null,
        };
        return field is not null &&
            _types.GetTypeDefinition(field.DeclaringType).Methods.Select(_methods.GetMethod)
                .Any(static method => method.Name == ".cctor") &&
            !_initializedFields.IsInitializedFor(accessor.Method.Definition, accessor.Method.DeclaringType,
                accessor.Body.Instructions, accessor.Body.ArrayBoundsProof, instruction);
    }

    private bool IsAllocatingStaticInitialization(
        CilInstruction instruction,
        IMembership<EntityKey> allocatingMethods,
        IMembership<string> allocatingConstructedMethods)
    {
        // The caller asked MayRunTypeInitializer first: the access has an initialization check.
        var field = _fields.GetField(CilOperands.FieldKey(instruction.Operand));
        var declaringType = (instruction.Operand as CilOperand.FieldInstance)?.Value.DeclaringType;
        return _initializerAllocations.IsAllocating(field.DeclaringType, declaringType,
            allocatingMethods, allocatingConstructedMethods);
    }

    private bool IsAllocatingMethodInitialization(
        MethodDefinitionModel method,
        CliTypeIdentity? declaringType,
        RootDecisionRequest request) =>
        _initializationTriggers.Classify(method) &&
        _initializerAllocations.IsAllocating(method.DeclaringType, declaringType,
            request.AllocatingMethods, request.AllocatingConstructedMethods);
}
