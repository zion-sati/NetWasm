// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.Methods;

using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed record WasmModulePlan(
    RuntimeImportSelection RuntimeImportSelection,
    FinalizationPlan Finalization,
    ImmutableArray<WasmFunctionImport> RuntimeImports,
    ImmutableArray<ManagedDefinitionEmission> OrderedMethods,
    ImmutableArray<ManagedMethodIdentity> OrderedConstructedMethods,
    StackTraceMethodPlan StackTraceMethods,
    ImmutableArray<MethodInstanceModel> DelegateInvokes,
    FunctionIndexMap FunctionIndices,
    InteropImportPlan InteropImports)
{
    public int StaticInitializerFunctionBase { get; init; }
    public NativeImportPlan NativeImports { get; init; } = NativeImportPlan.Empty;
    public NativeCallbackPlan NativeCallbacks { get; init; } = NativeCallbackPlan.Empty;
    public ImmutableArray<MethodInstanceModel> JSImportForwarders { get; init; } = [];
    // The shared virtual dispatch functions, which follow the delegate helpers.
    public ImmutableArray<SharedVirtualDispatchPlan> SharedVirtualDispatches { get; init; } = [];
}

internal sealed class WasmModulePlanner(
    ITypeRepository types,
    IMethodRepository methods,
    ITypeClassifier typeClassifier,
    IRuntimeIntrinsicRegistry intrinsics,
    IInteropImportPlanner interopImportPlanner,
    IRuntimeImportResolver runtimeImports,
    IStackTraceMethodPlanBuilder stackTraceMethods,
    IWasmModulePlanInvariantValidator invariants,
    INativeImportPlanner nativeImports,
    INativeCallbackPlanBuilder callbackPlans,
    INativeCallSitePlanner callSitePlans,
    IFinalizationPlanBuilder finalizationPlans) : IWasmModulePlanner
{
    private readonly INativeCallSitePlanner _callSitePlans = callSitePlans ??
        throw new ArgumentNullException(nameof(callSitePlans));
    private readonly INativeImportPlanner _nativeImports = nativeImports ??
        throw new ArgumentNullException(nameof(nativeImports));
    private readonly INativeCallbackPlanBuilder _callbackPlans = callbackPlans ??
        throw new ArgumentNullException(nameof(callbackPlans));
    private readonly IFinalizationPlanBuilder _finalizationPlans = finalizationPlans ??
        throw new ArgumentNullException(nameof(finalizationPlans));
    public WasmModulePlan Build(
        WasmEmissionRequest request,
        ImmutableArray<StructuredMethodEmission> methodEmissions)
    {
        // The runtime intrinsics the program calls, found in one pass over its instructions.
        var calledIntrinsics = CalledIntrinsics(methodEmissions).ToHashSet();
        var hasInteropTerminalBoundary =
            !request.HostCallbacks.IsEmpty ||
            request.NativeCallbacks.Count != 0 ||
            (request.UseJavaScriptExportBoundary ||
             request.ModuleProfile == WasmModuleProfile.CoreApplication) &&
             request.RequestedExports.Count != 0;
        var finalization = _finalizationPlans.Build(methodEmissions);
        var includeTerminalExceptionReporter =
            request.EntryPointProfile == WasmEntryPointProfile.Process &&
            request.StructuredDiagnostics ||
            hasInteropTerminalBoundary;
        var runtimeImportSelection = new RuntimeImportSelection(
            request.ModuleProfile,
            includeTerminalExceptionReporter,
            request.EmitStackTrace,
            request.RequestedExports.Values.Any(request.JavaScriptAsyncBindings.ContainsKey),
            RequiresEphemeronHandles(calledIntrinsics),
            // Only the reporter's boundaries raise: a module without one, such as a WIT worker's, imports
            // nothing its host must provide for terminal exceptions.
            includeTerminalExceptionReporter,
            finalization.RequiresRuntime,
            RequiresWeakHandles(calledIntrinsics),
            calledIntrinsics.Contains(RuntimeIntrinsic.RandomSeed),
            calledIntrinsics.Contains(RuntimeIntrinsic.ArraySetValue),
            // A process that reports no exceptions traps on an unhandled one after the hint.
            request.EntryPointProfile == WasmEntryPointProfile.Process && !includeTerminalExceptionReporter,
            calledIntrinsics.Contains(RuntimeIntrinsic.ObjectClone),
            calledIntrinsics.Contains(RuntimeIntrinsic.AllocateUninitializedArray),
            request.ReferenceWriteBarrier,
            calledIntrinsics.Contains(RuntimeIntrinsic.GcObjectGeneration),
            calledIntrinsics.Overlaps(EventLoopCollectionIntrinsics),
            calledIntrinsics.Contains(RuntimeIntrinsic.GcCollectYoung),
            request.SharedArrays is not null,
            calledIntrinsics.Contains(RuntimeIntrinsic.ReportDispatchMiss),
            calledIntrinsics.Contains(RuntimeIntrinsic.StackCheckDepthRise));
        var selectedRuntimeImports = runtimeImports.Resolve(runtimeImportSelection);
        var runtimeImportCount = selectedRuntimeImports.Length;
        var interopImports = interopImportPlanner.Build(request, runtimeImportCount);
        var helperImportCount = interopImports.Imports.Length;
        var witImportIdentities = request.WitImportMethods
            .Select(method => method.WitImport!.Identity)
            .Distinct()
            .ToImmutableArray();
        var nativeImportPlan = _nativeImports.Plan(request.MethodInstances.Values);
        var callbackGetterBase = runtimeImportCount + helperImportCount +
            request.JSImportMethods.Length + witImportIdentities.Length +
            nativeImportPlan.Imports.Length;
        var callbackPlan = request.NativeCallbacks.Count == 0
            ? NativeCallbackPlan.Empty
            : _callbackPlans.Build(
                request.NativeCallbacks,
                request.AddressedNativeCallbacks,
                callbackGetterBase);
        // The trampolines unmanaged calli sites call follow the callback getters.
        nativeImportPlan = nativeImportPlan with
        {
            CallSites = _callSitePlans.Plan(
                UnmanagedCallSites(request),
                runtimeImportCount + helperImportCount + request.JSImportMethods.Length +
                    witImportIdentities.Length + nativeImportPlan.Imports.Length +
                    callbackPlan.AddressedMethods.Length),
        };
        var importedFunctionCount = runtimeImportCount + helperImportCount +
            request.JSImportMethods.Length + witImportIdentities.Length +
            nativeImportPlan.Imports.Length + callbackPlan.AddressedMethods.Length +
            nativeImportPlan.CallSites.Trampolines.Length;
        var firstManagedImportIndex = runtimeImportCount + helperImportCount;
        var witImportIndices = witImportIdentities
            .Select((identity, index) => (Identity: identity, Index: new WasmFunctionIndex(
                firstManagedImportIndex + request.JSImportMethods.Length + index)))
            .ToImmutableDictionary(item => item.Identity, item => item.Index);
        var importedMethodIndices = request.JSImportMethods
            .Select((method, index) => (method.Key, Index: new WasmFunctionIndex(
                firstManagedImportIndex + index)))
            .Concat(request.WitImportMethods.Select(method => (
                method.Key,
                Index: witImportIndices[method.WitImport!.Identity])))
            .Concat(nativeImportPlan.Methods.Select(import => (
                import.Method.Definition.Key,
                Index: new WasmFunctionIndex(firstManagedImportIndex + request.JSImportMethods.Length +
                    witImportIdentities.Length + nativeImportPlan.ImportPositions[import.Method.Definition.Key]))))
            .ToImmutableDictionary(item => item.Key, item => item.Index);
        var constructedIdentities = request.ConstructedMethods.Keys
            .ToHashSet(StringComparer.Ordinal);
        var orderedMethods = methodEmissions
            .Where(emission => !constructedIdentities.Contains(emission.Identity.CanonicalName))
            .Select(emission => new ManagedDefinitionEmission(
                emission.Identity,
                emission.Method.Header.Method.Key))
            .OrderBy(
                emission => emission.Identity.CanonicalName,
                StringComparer.Ordinal)
            .ToImmutableArray();
        var orderedConstructedMethods = methodEmissions
            .Where(emission => constructedIdentities.Contains(emission.Identity.CanonicalName))
            .Select(emission => emission.Identity)
            .OrderBy(
                identity => identity.CanonicalName,
                StringComparer.Ordinal)
            .ToImmutableArray();
        var orderedMethodKeys = orderedMethods
            .Select(method => method.MethodKey)
            .ToImmutableArray();
        if (orderedMethodKeys.Distinct().Count() != orderedMethodKeys.Length ||
            orderedMethods
                .Select(method => method.Identity.CanonicalName)
                .Distinct(StringComparer.Ordinal)
                .Count() != orderedMethods.Length)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.CompilerInvariant,
                "DUPLICATE_MANAGED_DEFINITION: managed definition keys and identities must be unique."));
        }

        var orderedConstructedMethodKeys = orderedConstructedMethods
            .Select(identity => identity.CanonicalName)
            .ToImmutableArray();
        // A known-argument copy's frames are its method's (MethodInstanceModel.WithoutKnownArguments), which has a frame even
        // when every call reaches a copy.
        var constructedInstances = request.EmitStackTrace
            ? orderedConstructedMethodKeys.Select(name => request.MethodInstances[name]).ToImmutableArray()
            : [];
        var copiedMethods = constructedInstances
            .Where(static method => method.KnownArguments is not null)
            .Select(static method => method.WithoutKnownArguments())
            .ToImmutableArray();
        var stackTraceConstructedMethods = constructedInstances
            .Where(static method => method.KnownArguments is null)
            .Concat(copiedMethods.Where(static method => method.IsConstructed))
            .Select(static method => new StackTraceConstructedMethod(method.CanonicalName, method.Definition.Key))
            .DistinctBy(static method => method.Name, StringComparer.Ordinal)
            .OrderBy(static method => method.Name, StringComparer.Ordinal)
            .ToImmutableArray();
        var stackTraceDirectMethods = orderedMethodKeys
            .Concat(copiedMethods
                .Where(static method => !method.IsConstructed)
                .OrderBy(static method => method.CanonicalName, StringComparer.Ordinal)
                .Select(static method => method.Definition.Key))
            .Distinct()
            .ToImmutableArray();
        var stackTracePlan = stackTraceMethods.Build(
            request.EmitStackTrace,
            stackTraceDirectMethods,
            stackTraceConstructedMethods,
            request.SourceLocations);
        var functionIndices = orderedMethodKeys
            .Select((key, index) => (
                key,
                Index: new WasmFunctionIndex(importedFunctionCount + index)))
            .ToImmutableDictionary(item => item.key, item => item.Index);
        var constructedFunctionIndices =
            orderedConstructedMethodKeys
                .Select((key, index) => (
                    key,
                    Index: new WasmFunctionIndex(
                        importedFunctionCount + orderedMethods.Length + index)))
                .ToImmutableDictionary(
                    item => item.key,
                    item => item.Index,
                    StringComparer.Ordinal);
        var delegateInvokes = request.Methods.Values
            .Concat(request.ConstructedMethods.Values)
            .SelectMany(method => method.Header.Instructions)
            .Where(instruction => instruction.Operation is CilOperation.CallVirtual or CilOperation.Call or
                CilOperation.LoadFunction or CilOperation.LoadVirtualFunction)
            .Select(GetMethodInstance)
            .Where(method =>
                method.Definition.Name == "Invoke" &&
                typeClassifier.IsDelegateType(method.Definition.DeclaringType))
            .Concat(request.HostCallbacks.Select(callback => callback.Invoke))
            .Concat(request.MemberExecution.DelegateInvocation?.Methods.Values ?? [])
            .DistinctBy(method => method.DeclaringType.CanonicalName)
            .OrderBy(method => method.DeclaringType.CanonicalName, StringComparer.Ordinal)
            .ToImmutableArray();
        // Every implicit and explicit throw calls the shared throw function, which follows
        // the managed methods. ExceptionDispatchInfo's rethrow has its own when reachable.
        var managedThrowFunction = importedFunctionCount + orderedMethods.Length +
            orderedConstructedMethods.Length;
        var hasManagedRethrowFunction = calledIntrinsics.Contains(RuntimeIntrinsic.ExceptionDispatchPreserved);
        var throwFunctionCount = hasManagedRethrowFunction ? 2 : 1;
        var delegateInvokeHelperIndices = delegateInvokes
            .Select((method, index) => (
                method.DeclaringType.CanonicalName,
                Index: new WasmFunctionIndex(managedThrowFunction + throwFunctionCount + index)))
            .ToImmutableDictionary(
                item => item.CanonicalName,
                item => item.Index,
                StringComparer.Ordinal);
        var delegateMulticastHelperIndices = delegateInvokes
            .Select((method, index) => (
                method.DeclaringType.CanonicalName,
                Index: new WasmFunctionIndex(
                    managedThrowFunction + throwFunctionCount + delegateInvokes.Length + index)))
            .ToImmutableDictionary(
                item => item.CanonicalName,
                item => item.Index,
                StringComparer.Ordinal);
        var sharedVirtualDispatches = SharedVirtualDispatch.Plan(request.DispatchCallSites.Values, intrinsics);
        var sharedVirtualDispatchBase = managedThrowFunction + throwFunctionCount + delegateInvokes.Length * 2;
        var sharedVirtualDispatchIndices = sharedVirtualDispatches
            .Select((dispatch, index) => (dispatch.Declaration.CanonicalName,
                Index: new WasmFunctionIndex(sharedVirtualDispatchBase + index)))
            .ToImmutableDictionary(item => item.CanonicalName, item => item.Index, StringComparer.Ordinal);
        var helperBase = sharedVirtualDispatchBase + sharedVirtualDispatches.Length;
        interopImports = interopImports with { RequiresExportFailure = request.ProducesJavaScriptErrors };
        if (!request.JavaScriptConversions.IsEmpty)
        {
            interopImports = interopImports with
            {
                Conversions = request.JavaScriptConversions.ToImmutableDictionary(
                    conversion => conversion.Key,
                    conversion => functionIndices[conversion.Value.Definition.Key].Value,
                    StringComparer.Ordinal),
            };
        }
        var plan = new WasmModulePlan(
            runtimeImportSelection,
            finalization,
            selectedRuntimeImports,
            orderedMethods,
            orderedConstructedMethods,
            stackTracePlan,
            delegateInvokes,
            new FunctionIndexMap(
                functionIndices,
                constructedFunctionIndices,
                delegateInvokeHelperIndices,
                importedMethodIndices)
            {
                ManagedThrowFunctionIndex = OptionalFunctionIndex.At(managedThrowFunction),
                ManagedRethrowFunctionIndex = hasManagedRethrowFunction
                    ? OptionalFunctionIndex.At(managedThrowFunction + 1)
                    : OptionalFunctionIndex.Missing,
                DelegateMulticastHelpers = delegateMulticastHelperIndices,
                SharedVirtualDispatches = sharedVirtualDispatchIndices,
                DelegateInvokeMethods = delegateInvokes
                    .Where(method => !method.IsConstructed)
                    .ToImmutableDictionary(
                        method => method.Definition.Key,
                        method => delegateInvokeHelperIndices[method.DeclaringType.CanonicalName]),
                ConstructedDelegateInvokeMethods = delegateInvokes
                    .Where(method => method.IsConstructed)
                    .ToImmutableDictionary(
                        method => method.CanonicalName,
                        method => delegateInvokeHelperIndices[method.DeclaringType.CanonicalName],
                        StringComparer.Ordinal),
            },
            interopImports)
        {
            StaticInitializerFunctionBase = helperBase,
            SharedVirtualDispatches = sharedVirtualDispatches,
            NativeImports = nativeImportPlan,
            NativeCallbacks = callbackPlan,
        };
        invariants.Validate(request, methodEmissions, plan);
        return plan;
    }

    private static IEnumerable<NativeCallSiteUse> UnmanagedCallSites(WasmEmissionRequest request) =>
        request.Methods.Values
            .Concat(request.ConstructedMethods.Values)
            .SelectMany(method => method.Header.Instructions
                .Where(instruction => instruction.Operand is CilOperand.CallSite { Unmanaged: true })
                .Select(instruction => new NativeCallSiteUse(
                    ((CilOperand.CallSite)instruction.Operand).Signature,
                    method.Header.MethodInstance?.CanonicalName ?? method.Header.Method.Name,
                    instruction.Offset,
                    method.Header.Method.NativeMarshalling)));

    private static bool RequiresEphemeronHandles(HashSet<RuntimeIntrinsic> called) =>
        called.Any(static intrinsic => intrinsic is RuntimeIntrinsic.EphemeronHandleCreate or
                RuntimeIntrinsic.EphemeronHandleGetKey or
                RuntimeIntrinsic.EphemeronHandleGetValue or
                RuntimeIntrinsic.EphemeronHandleSetTargetToNull or
                RuntimeIntrinsic.EphemeronHandleSetValue or
                RuntimeIntrinsic.EphemeronHandleRelease);

    // The WASI event loop's collection asks the runtime for both.
    private static readonly RuntimeIntrinsic[] EventLoopCollectionIntrinsics =
        [RuntimeIntrinsic.GcCollectWhenIdle, RuntimeIntrinsic.GcCollectWhenQuiet];

    private static bool RequiresWeakHandles(HashSet<RuntimeIntrinsic> called) =>
        called.Any(static intrinsic => intrinsic is RuntimeIntrinsic.WeakHandleCreate or
                RuntimeIntrinsic.WeakHandleGet or
                RuntimeIntrinsic.WeakHandleSet or
                RuntimeIntrinsic.WeakHandleRelease);

    private IEnumerable<RuntimeIntrinsic> CalledIntrinsics(
        ImmutableArray<StructuredMethodEmission> methodEmissions)
    {
        foreach (var instruction in methodEmissions
            .SelectMany(static emission => emission.Method.Header.Instructions)
            .Where(static instruction =>
                instruction.Operation is CilOperation.Call or CilOperation.CallVirtual))
        {
            if (intrinsics.TryGetIntrinsic(CilOperands.MethodKey(instruction.Operand), out var intrinsic))
            {
                yield return intrinsic;
            }
        }
    }

    // A callvirt names its method by instance or by definition.
    private MethodInstanceModel GetMethodInstance(CilInstruction instruction)
    {
        if (instruction.Operand is CilOperand.MethodInstance method)
        {
            return method.Value;
        }
        var definition = methods.GetMethod(((CilOperand.Entity)instruction.Operand).Key);
        return new(definition, GetTypeIdentity(definition.DeclaringType), [], definition.Signature);
    }

    private CliTypeIdentity GetTypeIdentity(EntityKey key)
    {
        var type = types.GetTypeDefinition(key);
        return CliTypeIdentity.Named(
            key.Assembly,
            type.Namespace,
            type.Name,
            type.IsValueType);
    }
}
